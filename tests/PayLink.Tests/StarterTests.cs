using PayLink.Contracts;

namespace PayLink.Tests;

public class StarterTests
{
    [Fact]
    public void Quote_total_is_principal_plus_fee()
    {
        var price = new Quote(350.00m, 2.50m, 1.00m);
        Assert.Equal(352.50m, price.Total);
    }

    [Fact]
    public void Contract_has_exactly_the_eight_states_in_the_brief()
    {
        var names = new[] { "Initiated", "FundsHeld", "SentToBiller", "Completed", "Failed", "Unknown", "Rejected", "Refunded" };
        Assert.Equal(names, Enum.GetNames<PaymentState>());
    }
}
