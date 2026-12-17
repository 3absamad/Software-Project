# State pattern: payment lifecycle transitions

## Problem

A PayLink payment must move only through the nine legal transitions defined in [payment-state.puml](../design/payment-state.puml). Illegal skips such as `Unknown -> Refunded`, `Initiated -> Completed`, or any transition out of terminal states (`Completed`, `Rejected`, `Refunded`) could release held funds prematurely or trigger duplicate captures.

## Code before refactoring (`068875d`)

The initial TDD green implementation in `PayLink/Modules/Checkout/Payments/PaymentStateMachine.cs` enforced the 9 transitions using a flat tuple `switch` expression:

```csharp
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
```

## AI refactoring prompt and answer

The M2 handoff (`docs/team/M2-Payments.md`) instructed:
> Start with a failing transition test that forbids Unknown -> Refunded. Implement only the nine allowed transitions. Parameterize all 64 ordered pairs including self-transitions... The state machine itself rejects illegal moves.

The AI extracted `IPaymentLifecycleState`, an abstract `PaymentLifecycleState` base class storing the allowed outgoing transitions per state, and concrete classes (`InitiatedLifecycleState`, `FundsHeldLifecycleState`, `SentToBillerLifecycleState`, `UnknownLifecycleState`, `FailedLifecycleState`, `TerminalLifecycleState`), indexed in `PaymentStateMachine`.

## Human technical critique

- **What improved:** Each state explicitly owns its outgoing edge list and terminal flag (`TerminalLifecycleState`), making terminal immutability and state-specific rules self-contained rather than scattered in `if`/`switch` blocks inside `PaymentOrchestrator`.
- **What needed caution:** Adding the state-object layer alone does not guard against duplicate external callbacks or concurrent retries on `SentToBiller`/`Unknown`. In `PaymentOrchestrator.ResolveAsync`, we explicitly check `HasResolutionSourceAsync` and `IsTerminal(payment.State)` *before* invoking `stateMachine.Transition` so late or duplicate terminal events are logged and ignored instead of raising `InvalidPaymentTransitionException`.

## Final code and tests (`62222ab`)

- State machine: [PaymentStateMachine.cs](../../PayLink/Modules/Checkout/Payments/PaymentStateMachine.cs)
- Tests (all 64 pairs + terminal checks): [PaymentStateMachineTests.cs](../../tests/PayLink.Tests/Checkout/PaymentStateMachineTests.cs)
