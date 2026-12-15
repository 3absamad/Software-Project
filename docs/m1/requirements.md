# M1 requirements traceability

| Requirement | Implementation evidence | Remaining validation |
|---|---|---|
| FR-1 | AccountService, AccountsController; basic customer registration tests | Integrated host |
| FR-2 | AdminSupportController; verification and tier tests | Integrated admin login |
| FR-3 | WalletQueriesController, WalletQueriesTests | Integrated API |
| FR-4 | WalletTopUpService, WalletTopUpTests, HTTP evidence | Integrated agent flow |
| FR-5 | WalletModel, WalletService, balanced settlement tests | Integrated ledger checks |
| FR-12/17 (ledger) | Capture/release, settlement tests, commission and promotion assertions | M2/M3 payment lifecycle |
| FR-18/19 (limits/blocking) | FraudHandlers, FraudTests, M1FinancialEvidenceTests | Integrated payment rejection and persistence |
| FR-21 | Support block/unblock, AdminSupportTests | Integrated support authentication |
| FR-24 (limits) | Admin limits update | M2 pricing coordination |
| FR-25 | AuditService and financial audit assertions | System-wide audit linkage counts |

Implementation presence and reported local passes are not equivalent to full assignment acceptance. HC4 full API payment race, final CI coverage, and cross-module audit measurements remain open.
