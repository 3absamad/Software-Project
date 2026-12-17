using PayLink.Contracts;
using PayLink.Modules.Checkout.Payments;

namespace PayLink.Tests.Checkout;

public sealed class PaymentStateMachineTests
{
    private readonly PaymentStateMachine _stateMachine = new();

    private static readonly HashSet<(PaymentState From, PaymentState To)> AllowedTransitions =
    [
        (PaymentState.Initiated, PaymentState.FundsHeld),
        (PaymentState.Initiated, PaymentState.Rejected),
        (PaymentState.FundsHeld, PaymentState.SentToBiller),
        (PaymentState.SentToBiller, PaymentState.Completed),
        (PaymentState.SentToBiller, PaymentState.Failed),
        (PaymentState.SentToBiller, PaymentState.Unknown),
        (PaymentState.Unknown, PaymentState.Completed),
        (PaymentState.Unknown, PaymentState.Failed),
        (PaymentState.Failed, PaymentState.Refunded)
    ];

    public static IEnumerable<object[]> All64StatePairs()
    {
        var states = Enum.GetValues<PaymentState>();
        foreach (var from in states)
        {
            foreach (var to in states)
            {
                yield return [from, to, AllowedTransitions.Contains((from, to))];
            }
        }
    }

    [Fact]
    public void Unknown_to_Refunded_is_forbidden()
    {
        Assert.False(_stateMachine.CanTransition(PaymentState.Unknown, PaymentState.Refunded));
        Assert.Throws<InvalidPaymentTransitionException>(
            () => _stateMachine.Transition(PaymentState.Unknown, PaymentState.Refunded));
    }

    [Theory]
    [MemberData(nameof(All64StatePairs))]
    public void All_64_ordered_state_pairs_enforce_only_the_nine_legal_transitions(
        PaymentState from,
        PaymentState to,
        bool expectedAllowed)
    {
        Assert.Equal(expectedAllowed, _stateMachine.CanTransition(from, to));

        if (expectedAllowed)
        {
            Assert.Equal(to, _stateMachine.Transition(from, to));
        }
        else
        {
            Assert.Throws<InvalidPaymentTransitionException>(() => _stateMachine.Transition(from, to));
        }
    }

    [Theory]
    [InlineData(PaymentState.Completed, true)]
    [InlineData(PaymentState.Rejected, true)]
    [InlineData(PaymentState.Refunded, true)]
    [InlineData(PaymentState.Initiated, false)]
    [InlineData(PaymentState.FundsHeld, false)]
    [InlineData(PaymentState.SentToBiller, false)]
    [InlineData(PaymentState.Failed, false)]
    [InlineData(PaymentState.Unknown, false)]
    public void Terminal_states_are_identified_accurately(PaymentState state, bool expectedTerminal)
    {
        Assert.Equal(expectedTerminal, _stateMachine.IsTerminal(state));
    }
}
