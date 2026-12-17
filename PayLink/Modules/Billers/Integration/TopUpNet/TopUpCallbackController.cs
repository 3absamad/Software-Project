using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PayLink.Contracts;

namespace PayLink.Modules.Billers.Integration.TopUpNet;

public sealed record TopUpCallback(
    [property: JsonPropertyName("paylink_reference")] string Reference,
    [property: JsonPropertyName("callback_reference")] string CallbackReference,
    [property: JsonPropertyName("status")] string Status);

[ApiController]
[Route("api/v1/callbacks/topupnet")]
public sealed class TopUpCallbackController(IConfiguration config, ICallbackInbox inbox,
    ILogger<TopUpCallbackController> log, IPayments? payments = null) : ControllerBase
{
    // The provider signs the exact body. Customer login tokens are not provider credentials.
    [AllowAnonymous]
    [HttpPost]
    [RequestSizeLimit(4096)]
    [Consumes("application/json")]
    [ProducesResponseType(200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(404)]
    [ProducesResponseType(409)]
    [ProducesResponseType(503)]
    public async Task<IActionResult> Receive(CancellationToken ct)
    {
        var secret = config["Billers:TopUpNet:CallbackSecret"];
        if (string.IsNullOrWhiteSpace(secret) || payments is null)
            return StatusCode(503);

        var signature = Request.Headers["X-TopUpNet-Signature"].ToString();
        if (signature.Length != 64 || !signature.All(char.IsAsciiHexDigit))
            return Unauthorized();

        using var stream = new MemoryStream();
        await Request.Body.CopyToAsync(stream, ct);
        var bytes = stream.ToArray();
        var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), bytes);
        if (!CryptographicOperations.FixedTimeEquals(expected, Convert.FromHexString(signature)))
            return Unauthorized();

        TopUpCallback? message;
        try
        {
            message = JsonSerializer.Deserialize<TopUpCallback>(bytes);
        }
        catch (JsonException)
        {
            return BadRequest();
        }

        if (message is null || string.IsNullOrWhiteSpace(message.Reference) || message.Reference.Length > 64
            || string.IsNullOrWhiteSpace(message.CallbackReference) || message.CallbackReference.Length > 100
            || message.Status is not ("success" or "failed"))
            return BadRequest();

        var payment = (await payments.FindAsync(message.Reference, ct))?.Order;
        if (payment is null)
            return NotFound();
        if (payment.Reference != message.Reference || payment.BillerCode != "TopUpNet" || payment.ServiceCode != "mobile")
            return Conflict();

        var result = await inbox.ProcessAsync(message, payment.PaymentId, async () =>
        {
            var success = message.Status == "success";
            var outcome = success ? new Outcome(BillerOutcome.Confirmed, message.CallbackReference, null)
                : new Outcome(BillerOutcome.Refused, message.CallbackReference, "Mobile top-up failed.");
            // M2 must reuse this key if a crash occurs after resolution but before receipt commit.
            var sourceId = "TopUpNet:" + message.CallbackReference;
            var resolved = await payments.ResolveAsync(message.Reference, outcome, sourceId, ct);
            return resolved?.Order.PaymentId == payment.PaymentId && (success ? resolved.State == PaymentState.Completed
                : resolved.State is PaymentState.Failed or PaymentState.Refunded);
        }, ct);

        if (result == Delivery.Duplicate)
            log.LogInformation("Duplicate TopUpNet callback for payment {PaymentId}", payment.PaymentId);

        return result switch
        {
            Delivery.Applied or Delivery.Duplicate => Ok(),
            Delivery.Conflict => Conflict(),
            _ => StatusCode(503)
        };
    }
}
