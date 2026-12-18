using PayLink.Contracts;
using PayLink.Modules.Messaging.Reconciliation;

namespace PayLink.Tests.Messaging;

public sealed class ReconciliationTests
{
    [Fact]
    public async Task Paid_settlement_against_local_failed_payment_is_reported_without_resolving_payment()
    {
        var failed = CreatePayment(PaymentState.Failed, "PL-FAIL-1", 102.50m);
        var payments = new TestPayments([failed]);
        var service = CreateService(payments, new TestStore());

        var report = await service.ReconcileAsync(
            new SettlementUpload("ElectroCo", new DateOnly(2026, 12, 15), true,
                "reference,amount,status\nPL-FAIL-1,100.00,paid\n"),
            CancellationToken.None);

        Assert.Contains(report.Findings, item => item.Type == ReconciliationFindingType.StateConflict);
        Assert.Equal(0, payments.ResolveCalls);
    }

    [Fact]
    public async Task Incomplete_file_does_not_treat_absent_completed_payment_as_a_failure()
    {
        var completed = CreatePayment(PaymentState.Completed, "PL-DONE-1", 102.50m);
        var payments = new TestPayments([completed]);
        var service = CreateService(payments, new TestStore());

        var report = await service.ReconcileAsync(
            new SettlementUpload("ElectroCo", new DateOnly(2026, 12, 15), false,
                "reference,amount,status\n"),
            CancellationToken.None);

        Assert.Equal(ReconciliationStatus.Incomplete, report.Status);
        Assert.DoesNotContain(report.Findings, item => item.Type == ReconciliationFindingType.MissingFromSettlement);
    }

    [Fact]
    public async Task Complete_file_can_resolve_unknown_payment_missing_from_settlement()
    {
        var unknown = CreatePayment(PaymentState.Unknown, "PL-UNKNOWN-1", 102.50m);
        var payments = new TestPayments([unknown]);
        var service = CreateService(payments, new TestStore());

        var report = await service.ReconcileAsync(
            new SettlementUpload("ElectroCo", new DateOnly(2026, 12, 15), true,
                "reference,amount,status\n"),
            CancellationToken.None);

        Assert.Equal(1, payments.ResolveCalls);
        Assert.StartsWith("settlement:ElectroCo:2026-12-15:PL-UNKNOWN-1:Refused", payments.LastSourceId);
        Assert.Contains(report.Findings, item => item.Type == ReconciliationFindingType.LateResultApplied);
    }

    [Fact]
    public async Task Repeated_upload_returns_the_existing_report_without_rechecking_payments()
    {
        var payments = new TestPayments([]);
        var service = CreateService(payments, new TestStore());
        var upload = new SettlementUpload("ElectroCo", new DateOnly(2026, 12, 15), true,
            "reference,amount,status\n");

        var first = await service.ReconcileAsync(upload, CancellationToken.None);
        var repeated = await service.ReconcileAsync(upload, CancellationToken.None);

        Assert.Equal(first.Id, repeated.Id);
        Assert.Equal(1, payments.ListCalls);
    }

    [Fact]
    public async Task Duplicate_header_is_rejected_as_malformed()
    {
        var service = CreateService(new TestPayments([]), new TestStore());

        var report = await service.ReconcileAsync(
            new SettlementUpload("ElectroCo", new DateOnly(2026, 12, 15), true,
                "reference,amount,amount,status\n"),
            CancellationToken.None);

        Assert.Equal(ReconciliationStatus.Rejected, report.Status);
        Assert.Contains(report.Findings, item => item.Type == ReconciliationFindingType.MalformedRow);
    }

    [Fact]
    public void Payment_event_maps_to_the_reconciliation_read_model()
    {
        var payment = CreatePayment(PaymentState.Completed, "PL-SNAPSHOT-1", 102.50m);
        var message = new PaymentEvent(Guid.NewGuid(), payment);

        var snapshot = ReconciliationPaymentEventConsumer.CreateSnapshot(message);

        Assert.Equal(message.EventId, snapshot.EventId);
        Assert.Equal(payment.Order.PaymentId, snapshot.PaymentId);
        Assert.Equal(payment.Order.Reference, snapshot.Reference);
        Assert.Equal(payment.State, snapshot.State);
        Assert.Equal(payment.Order.Price.Total, snapshot.Amount + snapshot.Fee);
    }

    [Theory]
    [InlineData("P,100.00,paid\nP,100.00,failed")]
    [InlineData("P,100.00,paid\nX,bad,paid")]
    [InlineData("P,102.505,paid")]
    [InlineData("P,0,paid")]
    [InlineData("P,102.50,other")]
    [InlineData("P,102.50")]
    [InlineData("P,100.00,paid,AquaCo,2026-12-15")]
    [InlineData("P,100.00,paid,ElectroCo,2026-12-14")]
    public async Task Invalid_file_never_resolves_unknown(string rows)
    {
        var payments = new TestPayments([CreatePayment(PaymentState.Unknown, "P", 102.50m)]);
        var header = rows.Contains("2026") ? "reference,amount,status,biller,date" : "reference,amount,status";
        var report = await CreateService(payments, new TestStore()).ReconcileAsync(
            new SettlementUpload("ElectroCo", new DateOnly(2026, 12, 15), true, header + "\n" + rows), default);
        Assert.Equal(0, payments.ResolveCalls);
        Assert.Equal(ReconciliationStatus.Rejected, report.Status);
    }

    [Fact]
    public async Task Complete_copy_after_partial_import_resolves_once()
    {
        var payments = new TestPayments([CreatePayment(PaymentState.Unknown, "P", 102.50m)]);
        var service = CreateService(payments, new TestStore());
        var upload = new SettlementUpload("ElectroCo", new DateOnly(2026, 12, 15), false, "reference,amount,status\nP,100.00,paid");
        await service.ReconcileAsync(upload, default);
        Assert.Equal(0, payments.ResolveCalls);
        var report = await service.ReconcileAsync(upload with { IsComplete = true }, default);
        await service.ReconcileAsync(upload with { IsComplete = true }, default);
        Assert.Equal(1, payments.ResolveCalls);
        Assert.Equal(report, await service.FindAsync(report.Id, default));
        Assert.Contains(report.Findings, f => f.Type == ReconciliationFindingType.LateResultApplied);
    }

    [Fact]
    public async Task Refunded_conflict_amount_mismatch_and_missing_rows_are_visible()
    {
        var payments = new TestPayments([CreatePayment(PaymentState.Refunded, "R", 100m),
            CreatePayment(PaymentState.Completed, "C", 100m)]);
        var report = await CreateService(payments, new TestStore()).ReconcileAsync(
            new SettlementUpload("ElectroCo", new DateOnly(2026, 12, 15), true,
                "reference,amount,status\nR,101,paid\nX,15,paid"), default);
        Assert.Contains(report.Findings, f => f.Type == ReconciliationFindingType.StateConflict);
        Assert.Contains(report.Findings, f => f.Type == ReconciliationFindingType.AmountMismatch);
        Assert.Contains(report.Findings, f => f.Type == ReconciliationFindingType.UnknownPayment);
        Assert.Contains(report.Findings, f => f.Type == ReconciliationFindingType.MissingFromSettlement);
        Assert.Equal(0, payments.ResolveCalls);
    }

    [Fact]
    public async Task Fee_inclusive_amount_cannot_resolve_a_biller_payment()
    {
        var payments = new TestPayments([CreatePayment(PaymentState.Unknown, "P", 352.50m)]);
        var report = await CreateService(payments, new TestStore()).ReconcileAsync(
            new SettlementUpload("ElectroCo", new DateOnly(2026, 12, 15), true,
                "reference,amount,status\nP,352.50,paid"), default);
        Assert.Contains(report.Findings, f => f.Type == ReconciliationFindingType.AmountMismatch);
        Assert.Equal(0, payments.ResolveCalls);
    }

    [Fact]
    public void Snapshot_uses_the_Cairo_business_day()
    {
        var payment = CreatePayment(PaymentState.Completed, "P", 352.50m) with
        {
            At = new DateTimeOffset(2026, 12, 15, 23, 10, 0, TimeSpan.Zero)
        };
        var snapshot = ReconciliationPaymentEventConsumer.CreateSnapshot(new PaymentEvent(Guid.NewGuid(), payment));
        Assert.Equal(new DateOnly(2026, 12, 16), snapshot.PaymentDate);
    }

    private static ReconciliationService CreateService(TestPayments payments, TestStore store) =>
        new(store, payments, TimeProvider.System);

    private static PaymentView CreatePayment(PaymentState state, string reference, decimal total)
    {
        var accountId = Guid.NewGuid();
        return new PaymentView(
            new Order(Guid.NewGuid(), reference, accountId, null, "ElectroCo", "electricity", "meter", new Quote(total - 2.50m, 2.50m, 0m)),
            state,
            DateTimeOffset.Parse("2026-12-15T12:00:00Z"),
            null);
    }

    private sealed class TestStore : IReconciliationStore
    {
        private readonly Dictionary<string, ReconciliationReport> reports = new(StringComparer.Ordinal);
        private readonly Dictionary<Guid, ReconciliationReport> byId = [];

        public Task<ReconciliationReport?> FindByHashAsync(string billerCode, DateOnly date, string fileHash, CancellationToken cancellationToken)
            => Task.FromResult(reports.GetValueOrDefault($"{billerCode}|{date:yyyy-MM-dd}|{fileHash}"));

        public Task<ReconciliationReport?> FindByIdAsync(Guid id, CancellationToken cancellationToken)
            => Task.FromResult(byId.GetValueOrDefault(id));

        public Task<ReconciliationReport> SaveAsync(ReconciliationReport report, CancellationToken cancellationToken)
        {
            reports[$"{report.BillerCode}|{report.SettlementDate:yyyy-MM-dd}|{report.FileHash}"] = report;
            byId[report.Id] = report;
            return Task.FromResult(report);
        }
    }

    private sealed class TestPayments(IReadOnlyList<PaymentView> localPayments) : IPayments
    {
        public int ResolveCalls { get; private set; }
        public int ListCalls { get; private set; }
        public string? LastSourceId { get; private set; }

        public Task<PaymentView?> FindAsync(string reference, CancellationToken cancellationToken)
            => Task.FromResult(localPayments.SingleOrDefault(item => item.Order.Reference == reference));

        public Task<PaymentView?> ResolveAsync(string reference, Outcome outcome, string sourceId, CancellationToken cancellationToken)
        {
            ResolveCalls++;
            LastSourceId = sourceId;
            var payment = localPayments.SingleOrDefault(item => item.Order.Reference == reference);
            return Task.FromResult(payment is null ? null : payment with
            {
                State = outcome.Status == BillerOutcome.Confirmed ? PaymentState.Completed : PaymentState.Failed
            });
        }

        public Task<IReadOnlyList<PaymentView>> ListAsync(string billerCode, DateOnly day, CancellationToken cancellationToken)
        {
            ListCalls++;
            return Task.FromResult(localPayments);
        }
    }
}
