using PayLink.Contracts;

namespace PayLink.Modules.Checkout.Payments;

public sealed class InvalidPaymentTransitionException(PaymentState from, PaymentState to)
    : InvalidOperationException($"Illegal payment state transition from {from} to {to}.")
{
    public PaymentState From { get; } = from;
    public PaymentState To { get; } = to;
}

public interface IPaymentLifecycleState
{
    PaymentState State { get; }
    bool IsTerminal { get; }
    bool CanTransitionTo(PaymentState target);
}

internal abstract class PaymentLifecycleState(PaymentState state, params PaymentState[] allowedTargets)
    : IPaymentLifecycleState
{
    private readonly HashSet<PaymentState> _allowed = [.. allowedTargets];

    public PaymentState State { get; } = state;
    public virtual bool IsTerminal => false;
    public bool CanTransitionTo(PaymentState target) => _allowed.Contains(target);
}

internal sealed class InitiatedLifecycleState()
    : PaymentLifecycleState(PaymentState.Initiated, PaymentState.FundsHeld, PaymentState.Rejected);

internal sealed class FundsHeldLifecycleState()
    : PaymentLifecycleState(PaymentState.FundsHeld, PaymentState.SentToBiller);

internal sealed class SentToBillerLifecycleState()
    : PaymentLifecycleState(PaymentState.SentToBiller, PaymentState.Completed, PaymentState.Failed, PaymentState.Unknown);

internal sealed class UnknownLifecycleState()
    : PaymentLifecycleState(PaymentState.Unknown, PaymentState.Completed, PaymentState.Failed);

internal sealed class FailedLifecycleState()
    : PaymentLifecycleState(PaymentState.Failed, PaymentState.Refunded);

internal sealed class TerminalLifecycleState(PaymentState state)
    : PaymentLifecycleState(state)
{
    public override bool IsTerminal => true;
}

public sealed class PaymentStateMachine
{
    private static readonly IReadOnlyDictionary<PaymentState, IPaymentLifecycleState> States =
        new IPaymentLifecycleState[]
        {
            new InitiatedLifecycleState(),
            new FundsHeldLifecycleState(),
            new SentToBillerLifecycleState(),
            new UnknownLifecycleState(),
            new FailedLifecycleState(),
            new TerminalLifecycleState(PaymentState.Completed),
            new TerminalLifecycleState(PaymentState.Rejected),
            new TerminalLifecycleState(PaymentState.Refunded)
        }.ToDictionary(item => item.State);

    public IPaymentLifecycleState GetState(PaymentState state) =>
        States.TryGetValue(state, out var behavior)
            ? behavior
            : throw new ArgumentOutOfRangeException(nameof(state), state, "Unsupported payment state.");

    public bool IsTerminal(PaymentState state) => GetState(state).IsTerminal;

    public bool CanTransition(PaymentState from, PaymentState to) => GetState(from).CanTransitionTo(to);

    public PaymentState Transition(PaymentState from, PaymentState to)
    {
        var current = GetState(from);
        if (!current.CanTransitionTo(to))
        {
            throw new InvalidPaymentTransitionException(from, to);
        }

        return to;
    }
}
