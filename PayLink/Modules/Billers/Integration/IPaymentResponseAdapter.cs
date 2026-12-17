using PayLink.Contracts;

namespace PayLink.Modules.Billers.Integration;

public interface IPaymentResponseAdapter
{
    Outcome MapPaymentResponse(string payload);
}
