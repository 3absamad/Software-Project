using PayLink.Contracts;
using PayLink.Modules.Billers.Integration.AquaCo;

namespace PayLink.Tests.Billers;

public class AquaCoAdapterTests
{
    [Fact]
    public void Explicit_overpayment_refusal_preserves_the_provider_reason()
    {
        const string xml = """
            <soap:Envelope xmlns:soap="http://schemas.xmlsoap.org/soap/envelope/"
                           xmlns:water="urn:paylink:aquaco:v1">
              <soap:Body>
                <water:PaymentResponse>
                  <water:Status>REJECTED</water:Status>
                  <water:ErrorCode>OVERPAYMENT</water:ErrorCode>
                  <water:Reason>Payment exceeds the outstanding balance.</water:Reason>
                </water:PaymentResponse>
              </soap:Body>
            </soap:Envelope>
            """;
        var adapter = new AquaCoAdapter();

        Outcome result = adapter.MapPaymentResponse(xml);

        Assert.Equal(BillerOutcome.Refused, result.Status);
        Assert.Equal("Payment exceeds the outstanding balance.", result.Reason);
    }

    [Theory]
    [InlineData("<ErrorCode>AQ42</ErrorCode>", "AQ42")]
    [InlineData("<Reason>  </Reason><ErrorCode> AQ42 </ErrorCode>", "AQ42")]
    [InlineData("<Reason> Invoice closed </Reason><ErrorCode>AQ42</ErrorCode>", "Invoice closed")]
    [InlineData("", "AquaCo rejected the payment.")]
    public void Rejection_uses_reason_then_code_then_default(string details, string expected)
    {
        var xml = Envelope($"<PaymentResponse><Status> REJECTED </Status>{details}</PaymentResponse>");

        var result = new AquaCoAdapter().MapPaymentResponse(xml);

        Assert.Equal(BillerOutcome.Refused, result.Status);
        Assert.Equal(expected, result.Reason);
        Assert.Null(result.ExternalReference);
    }

    [Fact]
    public void Soap_12_rejection_is_recognized_with_a_different_prefix()
    {
        var xml = Envelope("<PaymentResponse><Status>REJECTED</Status></PaymentResponse>",
            "http://www.w3.org/2003/05/soap-envelope");

        var result = new AquaCoAdapter().MapPaymentResponse(xml);

        Assert.Equal(BillerOutcome.Refused, result.Status);
    }

    [Theory]
    [InlineData("<PaymentResponse/>")]
    [InlineData("<PaymentResponse><Status>PENDING</Status></PaymentResponse>")]
    [InlineData("<PaymentResponse><Status>REJECTED</Status><Status>CONFIRMED</Status></PaymentResponse>")]
    [InlineData("<PaymentResponse><Status><Code>REJECTED</Code></Status></PaymentResponse>")]
    [InlineData("<PaymentResponse xmlns='urn:other'><Status>REJECTED</Status></PaymentResponse>")]
    [InlineData("<s:Fault/><PaymentResponse><Status>REJECTED</Status></PaymentResponse>")]
    [InlineData("<s:Fault><Status>REJECTED</Status></s:Fault>")]
    public void Unclear_or_unrelated_body_is_inconclusive(string body)
    {
        var result = new AquaCoAdapter().MapPaymentResponse(Envelope(body));

        Assert.Equal(BillerOutcome.Inconclusive, result.Status);
    }

    [Theory]
    [InlineData("")]
    [InlineData("<broken")]
    [InlineData("<PaymentResponse><Status>REJECTED</Status></PaymentResponse>")]
    public void Missing_or_invalid_envelope_is_inconclusive(string xml)
    {
        var result = new AquaCoAdapter().MapPaymentResponse(xml);

        Assert.Equal(BillerOutcome.Inconclusive, result.Status);
    }

    [Fact]
    public void Document_type_declaration_invalidates_an_otherwise_explicit_refusal()
    {
        var xml = "<!DOCTYPE s:Envelope>" + Envelope("<PaymentResponse><Status>REJECTED</Status></PaymentResponse>");

        var result = new AquaCoAdapter().MapPaymentResponse(xml);

        Assert.Equal(BillerOutcome.Inconclusive, result.Status);
    }

    private static string Envelope(string body, string soap = "http://schemas.xmlsoap.org/soap/envelope/") =>
        $"""
        <s:Envelope xmlns:s="{soap}" xmlns="urn:paylink:aquaco:v1">
          <s:Body>{body}</s:Body>
        </s:Envelope>
        """;
}
