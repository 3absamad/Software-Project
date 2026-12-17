using PayLink.Contracts;
using PayLink.Modules.Messaging.Reconciliation;

namespace PayLink.Tests.Messaging;

public sealed class SettlementAmountTests
{
    [Theory]
    [InlineData("102.50", ReconciliationStatus.Complete)]
    [InlineData("102.500", ReconciliationStatus.Rejected)]
    [InlineData("102.501", ReconciliationStatus.Rejected)]
    public async Task Csv_amount_allows_at_most_two_fractional_digits(string amount, ReconciliationStatus expected)
    {
        var payments = new TestPayments([]);
        var service = new ReconciliationService(new TestStore(), payments, TimeProvider.System);
        var upload = new SettlementUpload("ElectroCo", new DateOnly(2026, 12, 15), true,
            $"reference,amount,status\nP,{amount},paid");

        var report = await service.ReconcileAsync(upload, CancellationToken.None);

        Assert.Equal(expected, report.Status);
        if (expected == ReconciliationStatus.Rejected)
        {
            Assert.Contains(report.Findings, f => f.Type == ReconciliationFindingType.MalformedRow);
            Assert.Equal(0, payments.ListCalls);
        }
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
