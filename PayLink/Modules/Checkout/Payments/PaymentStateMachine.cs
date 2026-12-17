using PayLink.Contracts;

namespace PayLink.Modules.Checkout.Payments;

public sealed class InvalidPaymentTransitionException(PaymentState from, PaymentState to)
    : InvalidOperationException($"Illegal payment state transition from {from} to {to}.")
{
    public PaymentState From { get; } = from;
    public PaymentState To { get; } = to;
}

public sealed class PaymentStateMachine
{
    public bool IsTerminal(PaymentState state) =>
        state is PaymentState.Completed or PaymentState.Rejected or PaymentState.Refunded;

    public bool CanTransition(PaymentState from, PaymentState to) => (from, to) switch
    {
        (PaymentState.Initiated, PaymentState.FundsHeld) => true,
        (PaymentState.Initiated, PaymentState.Rejected) => true,
        (PaymentState.FundsHeld, PaymentState.SentToBiller) => true,
        (PaymentState.SentToBiller, PaymentState.Completed) => true,
        (PaymentState.SentToBiller, PaymentState.Failed) => true,
        (PaymentState.SentToBiller, PaymentState.Unknown) => true,
        (PaymentState.Unknown, PaymentState.Completed) => true,
        (PaymentState.Unknown, PaymentState.Failed) => true,
        (PaymentState.Failed, PaymentState.Refunded) => true,
        _ => false
    };

    public PaymentState Transition(PaymentState from, PaymentState to)
    {
        if (!CanTransition(from, to))
        {
            throw new InvalidPaymentTransitionException(from, to);
        }

        return to;
    }
}
