# Adapter

## Problem and previous code

AquaCo sends SOAP responses. At 7fdfd10 an explicit refusal returned Inconclusive. The minimal implementation at 77cd37a coupled XML interpretation to the decision.

## AI evidence

The recorded M3 request asked for step-by-step guidance. Codex divided the work into a refusal test, minimal implementation and parser extraction. At 56321bf the parser was separated from the adapter decision.

## Design critique and resulting code

AquaCoPaymentResponse.Parse reads the wire format. AquaCoAdapter.MapPaymentResponse maps it to a shared outcome. Missing or conflicting evidence stays inconclusive. Treating malformed data as a refusal could release a valid hold. All 21 cases in the refactor run passed.

~~~bash
git diff 77cd37a 56321bf -- PayLink/Modules/Billers/Integration/AquaCo
~~~
