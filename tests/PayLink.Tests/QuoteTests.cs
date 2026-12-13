using PayLink.Contracts;

namespace PayLink.Tests;

public class QuoteTests
{
    [Fact]
    public void Zero_fee_keeps_the_total_equal_to_principal()
    {
        var quote = new Quote(200.01m, 0m, 0m);
        Assert.Equal(200.01m, quote.Total);
    }

    [Fact]
    public void Adding_a_commission_does_not_change_the_amount_charged()
    {
        var direct = new Quote(350.00m, 2.50m, 0m);
        var assisted = direct with { Commission = 1.00m };
        Assert.Equal(direct.Total, assisted.Total);
    }
}
