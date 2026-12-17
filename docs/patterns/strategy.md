# Strategy pattern: service fee calculation

## Problem

PayLink calculates service fees differently per utility service: fixed (`2.50` EGP for electricity and water), percentage with floor (`1.5%`, minimum `1.00` EGP for mobile top-up), and tiered (`2.00` EGP up to `200.00` EGP, `4.00` EGP above for internet), plus time-bounded zero-fee promotions and runtime admin updates (`FR-24`). Hardcoding conditional branches inside `InquiryService` or `PricingService` would force edits to pricing orchestration every time a new fee model is added.

## Code before strategy extraction

Without Strategy separation, `PricingService.QuoteAsync` would switch directly on `FeeRule.FeeType` inline and couple rounding, rate math, and tier thresholds into the quoting and promotion workflow.

## AI refactoring prompt and answer

The M2 handoff (`docs/team/M2-Payments.md`) instructed:
> Implement Strategy for fixed, percentage/minimum, tiered and promotion pricing. Price on the server. Commission is a fraction of the charged fee only if an authorized agent is involved. Use audited, reloadable fee/promotion settings.

The AI introduced `IFeeCalculationStrategy` with `FixedFeeStrategy`, `PercentageFeeStrategy`, `TieredFeeStrategy`, and `FeeStrategyResolver` registered through DI in `CheckoutRegistration`, leaving `PricingService` responsible only for rule lookup, active promotion override, and half-even 40% agent commission calculation.

## Human technical critique

- **What was fixed during design:** Initial `PricingService` queries read `PayLinkDbContext` directly (`db.Set<FeeRule>()`), which blocked isolated unit testing without SQL Server and risked leaving `PricingService` tied to EF internals. Extracting `IPricingStore` with `EfPricingStore` let all fee boundaries (`200.00` vs `200.01`, mobile `1.00` minimum, half-even rounding, and exact promotion timestamp edges) run as fast unit tests while preserving real SQL transactions in `EfPricingStore`.
- **Boundary verified:** Promotion overrides evaluate inclusive UTC boundaries (`StartDate <= now <= EndDate`) and force `Commission = 0.00m` when the promotional fee is `0.00m` so M1's `WalletService` invariant (`Commission <= Fee`) always holds.

## Final code and tests (`6b90f97`)

- Strategies and resolver: [FeeStrategies.cs](../../PayLink/Modules/Checkout/Pricing/FeeStrategies.cs)
- Pricing service & models: [PricingService.cs](../../PayLink/Modules/Checkout/Pricing/PricingService.cs), [PricingModels.cs](../../PayLink/Modules/Checkout/Pricing/PricingModels.cs)
- Tests: [PricingStrategyTests.cs](../../tests/PayLink.Tests/Checkout/PricingStrategyTests.cs)
