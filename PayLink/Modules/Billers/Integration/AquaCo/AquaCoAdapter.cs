using PayLink.Contracts;

namespace PayLink.Modules.Billers.Integration.AquaCo;

public sealed class AquaCoAdapter
{
    public Outcome MapPaymentResponse(string xml)
    {
        // An unrecognized response cannot justify releasing a payment hold.
        return new Outcome(BillerOutcome.Inconclusive, null, "Unrecognized AquaCo response.");
    }
}
