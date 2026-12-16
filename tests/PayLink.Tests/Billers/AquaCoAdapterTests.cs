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
}
