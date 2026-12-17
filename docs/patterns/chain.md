# Chain of Responsibility

## Problem and previous code

A retry must not count as a new fraud attempt. A competing request must see the latest available funds. The earlier WalletService.cs at eb99b7c kept hold logic in the service. Commit 9793c44 extracted HoldHandlers.cs.

## AI evidence

The original AI interaction is unavailable. The repository shows the resulting handler chain. A reviewer should compare the two revisions and verify the exact prompt with M1 before attributing any suggestion.

## Design critique and resulting code

WalletService composes the chain. WalletLockHandler precedes the balance decision. IdempotencyHandler runs before counting attempts. LedgerHoldHandler posts after validation. Moving a rule across the replay check could penalize an innocent retry. ConditionalHoldTests exercises the race.

~~~bash
git diff eb99b7c 9793c44 -- PayLink/Modules/Accounts/Wallet
~~~
