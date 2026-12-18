# Settlement reconciliation

The admin upload endpoint accepts a CSV with this header and one payment per row:

```csv
reference,amount,status
PL-123,350.00,paid
PL-124,88.50,failed
```

Amounts are decimal EGP values with a period as the decimal separator. Status is `paid` or `failed`. The upload form also includes `billerCode`, `settlementDate` (`YYYY-MM-DD`), and `isComplete`.

A complete file can establish that an Unknown payment is absent, which resolves it as failed through the payment module. An incomplete file never causes absent references to be treated as failures. A conflict such as a locally Failed payment listed as paid is saved for support review; reconciliation does not edit wallet entries or force a final payment state.

Repeated uploads with the same biller, date, completeness flag and file content return the existing report. The support endpoint reads a stored report by its ID.

## Nightly drop folder

When `PayLink:Reconciliation:NightlyEnabled` is true, the API scans the configured `PayLink:Reconciliation:DropFolder` every day at `RunAtUtc` (UTC, default `02:00`). Name each file `{BillerCode}_{yyyy-MM-dd}.csv`, for example `ElectroCo_2026-12-15.csv`. Add a sibling `.complete` marker (for example `ElectroCo_2026-12-15.csv.complete`) only when the biller's export is complete. Without that marker, the import compares rows that are present but does not treat absent payments as failures. Successfully handled files move to a `processed/` subfolder; failed imports stay in the drop folder for retry.

## Validation and alerts

Use the bill principal sent to the provider. A 350.00 bill with a 2.50 service fee appears as 350.00 in the export. Select the Cairo business day of payment creation. Each new report and its settlement_import audit entry are saved together. A replay returns the existing report without another audit entry. Provide positive amounts with at most two decimal places. Optional biller and date columns must match the upload metadata when present. See [example](settlement-example.csv). Duplicate references reject the entire file before payment resolution. Partial files never trigger resolution. The completeness flag is a trusted admin assertion, including for a header-only file. Only mark a verified export complete. An empty complete list can resolve all absent Unknown references as refused.

Support and Admin can poll GET /api/v1/support/reconciliations/alerts. A state conflict is critical. The endpoint displays stored findings and does not send external messages.
