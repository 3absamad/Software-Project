using PayLink.Contracts;

namespace PayLink.Modules.Billers.Integration.AquaCo;

[ResponseAdapter("AquaCo")]
public sealed class AquaCoAdapter : IPaymentResponseAdapter
{
    public Outcome MapPaymentResponse(string payload)
    {
        // Only an explicit refusal can justify a rejection outcome.
        if (AquaCoPaymentResponse.Parse(payload) is not { Status: "REJECTED" } refusal)
            return new Outcome(BillerOutcome.Inconclusive, null, "Unrecognized AquaCo response.");

        var reason = refusal.Reason ?? refusal.ErrorCode ?? "AquaCo rejected the payment.";
        return new Outcome(BillerOutcome.Refused, null, reason);
    }
}
