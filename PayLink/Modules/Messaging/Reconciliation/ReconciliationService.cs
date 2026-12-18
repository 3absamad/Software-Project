using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.VisualBasic.FileIO;
using PayLink.Contracts;
using PayLink.Data;
using PayLink.Modules.Messaging.Notifications;

namespace PayLink.Modules.Messaging.Reconciliation;

public enum ReconciliationStatus { Complete, Incomplete, Rejected }
public enum ReconciliationFindingType { MalformedRow, DuplicateReference, UnknownPayment, AmountMismatch, StateConflict, MissingFromSettlement, LateResultApplied }

public sealed record SettlementUpload(string BillerCode, DateOnly SettlementDate, bool IsComplete, string Csv);
public sealed record ReconciliationFinding(int? RowNumber, string? Reference, ReconciliationFindingType Type, string Details);
public sealed record ReconciliationReport(Guid Id, string BillerCode, DateOnly SettlementDate, ReconciliationStatus Status,
    bool IsComplete, string FileHash, DateTimeOffset CreatedAt, IReadOnlyList<ReconciliationFinding> Findings);

public sealed class ReconciliationBatchEntity
{
    public Guid Id { get; set; }
    public string BillerCode { get; set; } = string.Empty;
    public DateOnly SettlementDate { get; set; }
    public bool IsComplete { get; set; }
    public string FileHash { get; set; } = string.Empty;
    public ReconciliationStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class ReconciliationFindingEntity
{
    public Guid Id { get; set; }
    public Guid BatchId { get; set; }
    public int? RowNumber { get; set; }
    public string? Reference { get; set; }
    public ReconciliationFindingType Type { get; set; }
    public string Details { get; set; } = string.Empty;
}

public sealed class ReconciliationBatchConfiguration : IEntityTypeConfiguration<ReconciliationBatchEntity>
{
    public void Configure(EntityTypeBuilder<ReconciliationBatchEntity> builder)
    {
        builder.ToTable("reconciliation_batches");
        builder.HasKey(item => item.Id);
        builder.HasIndex(item => new { item.BillerCode, item.SettlementDate, item.FileHash }).IsUnique();
        builder.Property(item => item.BillerCode).HasMaxLength(80).IsRequired();
        builder.Property(item => item.FileHash).HasMaxLength(64).IsRequired();
        builder.Property(item => item.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.SettlementDate).HasColumnType("date");
        builder.Property(item => item.CreatedAt).HasColumnType("datetimeoffset");
    }
}

public sealed class ReconciliationFindingConfiguration : IEntityTypeConfiguration<ReconciliationFindingEntity>
{
    public void Configure(EntityTypeBuilder<ReconciliationFindingEntity> builder)
    {
        builder.ToTable("reconciliation_records");
        builder.HasKey(item => item.Id);
        builder.HasIndex(item => new { item.BatchId, item.RowNumber });
        builder.Property(item => item.Reference).HasMaxLength(120);
        builder.Property(item => item.Type).HasConversion<string>().HasMaxLength(32);
        builder.Property(item => item.Details).HasMaxLength(500).IsRequired();
        builder.HasOne<ReconciliationBatchEntity>().WithMany().HasForeignKey(item => item.BatchId).OnDelete(DeleteBehavior.Restrict);
    }
}

public interface IReconciliationStore
{
    Task<ReconciliationReport?> FindByHashAsync(string billerCode, DateOnly date, string fileHash, CancellationToken cancellationToken);
    Task<ReconciliationReport?> FindByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<ReconciliationReport> SaveAsync(ReconciliationReport report, CancellationToken cancellationToken);
}

public sealed class EfReconciliationStore(PayLinkDbContext dbContext, IAudit audit, IHttpContextAccessor http) : IReconciliationStore
{
    public async Task<ReconciliationReport?> FindByHashAsync(string billerCode, DateOnly date, string fileHash, CancellationToken cancellationToken)
    {
        var batch = await dbContext.Set<ReconciliationBatchEntity>().AsNoTracking()
            .SingleOrDefaultAsync(item => item.BillerCode == billerCode && item.SettlementDate == date && item.FileHash == fileHash, cancellationToken);
        return batch is null ? null : await BuildReportAsync(batch, cancellationToken);
    }

    public async Task<ReconciliationReport?> FindByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var batch = await dbContext.Set<ReconciliationBatchEntity>().AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        return batch is null ? null : await BuildReportAsync(batch, cancellationToken);
    }

    public async Task<ReconciliationReport> SaveAsync(ReconciliationReport report, CancellationToken cancellationToken)
    {
        var actor = http.HttpContext?.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "system";
        audit.Record(new AuditItem(actor, "settlement_import", report.Id.ToString(),
            $"{report.BillerCode} {report.SettlementDate:yyyy-MM-dd} {report.Status}", report.CreatedAt));
        dbContext.Set<ReconciliationBatchEntity>().Add(new ReconciliationBatchEntity
        {
            Id = report.Id,
            BillerCode = report.BillerCode,
            SettlementDate = report.SettlementDate,
            IsComplete = report.IsComplete,
            FileHash = report.FileHash,
            Status = report.Status,
            CreatedAt = report.CreatedAt
        });
        foreach (var finding in report.Findings)
        {
            dbContext.Set<ReconciliationFindingEntity>().Add(new ReconciliationFindingEntity
            {
                Id = Guid.NewGuid(),
                BatchId = report.Id,
                RowNumber = finding.RowNumber,
                Reference = finding.Reference,
                Type = finding.Type,
                Details = finding.Details
            });
        }
        await dbContext.SaveChangesAsync(cancellationToken);
        return report;
    }

    private async Task<ReconciliationReport> BuildReportAsync(ReconciliationBatchEntity batch, CancellationToken cancellationToken)
    {
        var findings = await dbContext.Set<ReconciliationFindingEntity>().AsNoTracking()
            .Where(item => item.BatchId == batch.Id)
            .OrderBy(item => item.RowNumber)
            .Select(item => new ReconciliationFinding(item.RowNumber, item.Reference, item.Type, item.Details))
            .ToListAsync(cancellationToken);
        return new ReconciliationReport(batch.Id, batch.BillerCode, batch.SettlementDate, batch.Status,
            batch.IsComplete, batch.FileHash, batch.CreatedAt, findings);
    }
}

public interface IReconciliationService
{
    Task<ReconciliationReport> ReconcileAsync(SettlementUpload upload, CancellationToken cancellationToken);
    Task<ReconciliationReport?> FindAsync(Guid id, CancellationToken cancellationToken);
}

public sealed class ReconciliationService(
    IReconciliationStore store,
    IPayments payments,
    TimeProvider timeProvider) : IReconciliationService
{
    private sealed record SettlementRow(int Number, string Reference, decimal Amount, BillerOutcome Outcome);

    public async Task<ReconciliationReport> ReconcileAsync(SettlementUpload upload, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(upload.BillerCode))
            throw new ArgumentException("A biller code is required.", nameof(upload));
        if (string.IsNullOrWhiteSpace(upload.Csv))
            throw new ArgumentException("The settlement CSV is empty.", nameof(upload));

        var hashInput = $"{upload.BillerCode.Trim()}|{upload.SettlementDate:yyyy-MM-dd}|{upload.IsComplete}|{upload.Csv}";
        var fileHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(hashInput)));
        var previous = await store.FindByHashAsync(upload.BillerCode.Trim(), upload.SettlementDate, fileHash, cancellationToken);
        if (previous is not null)
            return previous;

        var findings = new List<ReconciliationFinding>();
        var rows = Parse(upload, findings);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            if (!seen.Add(row.Reference))
                findings.Add(new ReconciliationFinding(row.Number, row.Reference,
                    ReconciliationFindingType.DuplicateReference, "Repeated reference. Review the entire file."));
        }

        var status = findings.Count > 0 ? ReconciliationStatus.Rejected
            : upload.IsComplete ? ReconciliationStatus.Complete : ReconciliationStatus.Incomplete;

        if (status != ReconciliationStatus.Rejected)
        {
            var localPayments = await payments.ListAsync(upload.BillerCode.Trim(), upload.SettlementDate, cancellationToken);
            var localByReference = localPayments.ToDictionary(item => item.Order.Reference, StringComparer.OrdinalIgnoreCase);
            foreach (var row in rows)
            {
                if (!localByReference.TryGetValue(row.Reference, out var local))
                {
                    findings.Add(new ReconciliationFinding(row.Number, row.Reference,
                        ReconciliationFindingType.UnknownPayment, "The settlement file contains a payment reference not found in PayLink."));
                    continue;
                }

                var amountMatches = row.Amount == local.Order.Price.Amount;
                if (!amountMatches)
                {
                    findings.Add(new ReconciliationFinding(row.Number, row.Reference,
                        ReconciliationFindingType.AmountMismatch,
                        $"PayLink recorded {local.Order.Price.Amount:0.00} EGP; the settlement file lists {row.Amount:0.00} EGP."));
                }

                if (local.State == PaymentState.Unknown && amountMatches && upload.IsComplete)
                {
                    var resolved = await payments.ResolveAsync(local.Order.Reference,
                        new Outcome(row.Outcome, null, "Authoritative biller settlement result."),
                        SourceId(upload, row.Reference, row.Outcome), cancellationToken);
                    if (resolved is not null)
                        findings.Add(new ReconciliationFinding(row.Number, row.Reference,
                            ReconciliationFindingType.LateResultApplied, $"The Unknown payment was resolved as {resolved.State}."));
                    continue;
                }

                var conflict = row.Outcome == BillerOutcome.Confirmed
                    ? local.State is PaymentState.Failed or PaymentState.Refunded or PaymentState.Rejected
                    : local.State is PaymentState.Completed;
                if (conflict)
                {
                    findings.Add(new ReconciliationFinding(row.Number, row.Reference,
                        ReconciliationFindingType.StateConflict,
                        $"PayLink says {local.State}; the settlement file says {row.Outcome}. Review required; no money was changed."));
                }
            }

            if (upload.IsComplete)
            {
                foreach (var local in localPayments)
                {
                    if (seen.Contains(local.Order.Reference) || local.State == PaymentState.Rejected)
                        continue;
                    if (local.State == PaymentState.Unknown)
                    {
                        var resolved = await payments.ResolveAsync(local.Order.Reference,
                            new Outcome(BillerOutcome.Refused, null, "Payment was absent from a complete settlement file."),
                            SourceId(upload, local.Order.Reference, BillerOutcome.Refused), cancellationToken);
                        if (resolved is not null)
                        {
                            findings.Add(new ReconciliationFinding(null, local.Order.Reference,
                                ReconciliationFindingType.LateResultApplied, "The Unknown payment was resolved as Failed from a complete settlement file."));
                            continue;
                        }
                    }
                    if (local.State is PaymentState.Completed or PaymentState.SentToBiller or PaymentState.Unknown)
                    {
                        findings.Add(new ReconciliationFinding(null, local.Order.Reference,
                            ReconciliationFindingType.MissingFromSettlement,
                            "PayLink has this payment, but it is absent from the complete settlement file."));
                    }
                }
            }
        }

        var report = new ReconciliationReport(Guid.NewGuid(), upload.BillerCode.Trim(), upload.SettlementDate,
            status, upload.IsComplete, fileHash, timeProvider.GetUtcNow(), findings);
        return await store.SaveAsync(report, cancellationToken);
    }

    public Task<ReconciliationReport?> FindAsync(Guid id, CancellationToken cancellationToken) => store.FindByIdAsync(id, cancellationToken);

    private static string SourceId(SettlementUpload upload, string reference, BillerOutcome outcome) =>
        $"settlement:{upload.BillerCode.Trim()}:{upload.SettlementDate:yyyy-MM-dd}:{reference}:{outcome}";

    private static bool TryParseSettlementAmount(string field, out decimal amount)
    {
        var text = field.Trim();
        var point = text.IndexOf('.');
        // Check the original digits because decimal equality ignores trailing zeros.
        if (point >= 0 && text.Length - point - 1 > 2)
        {
            amount = 0;
            return false;
        }

        const NumberStyles styles = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
        return decimal.TryParse(text, styles, CultureInfo.InvariantCulture, out amount) && amount > 0;
    }

    private static bool MatchesBatch(SettlementUpload upload, Dictionary<string, int> indices, string[] fields)
    {
        var matchingProvider = !indices.TryGetValue("biller", out var provider)
            || string.Equals(fields[provider], upload.BillerCode.Trim(), StringComparison.OrdinalIgnoreCase);
        var matchingDate = !indices.TryGetValue("date", out var day)
            || fields[day] == upload.SettlementDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return matchingProvider && matchingDate;
    }

    private static List<SettlementRow> Parse(SettlementUpload upload, List<ReconciliationFinding> findings)
    {
        var rows = new List<SettlementRow>();
        using var parser = new TextFieldParser(new StringReader(upload.Csv))
        {
            TextFieldType = FieldType.Delimited,
            HasFieldsEnclosedInQuotes = true,
            TrimWhiteSpace = true
        };
        parser.SetDelimiters(",");

        if (parser.EndOfData)
        {
            findings.Add(new ReconciliationFinding(1, null, ReconciliationFindingType.MalformedRow, "The CSV has no header row."));
            return rows;
        }

        string[]? headers;
        try
        {
            headers = parser.ReadFields();
        }
        catch (MalformedLineException)
        {
            findings.Add(new ReconciliationFinding(1, null, ReconciliationFindingType.MalformedRow, "The CSV header is malformed."));
            return rows;
        }
        if (headers is null)
        {
            findings.Add(new ReconciliationFinding(1, null, ReconciliationFindingType.MalformedRow, "The CSV has no header row."));
            return rows;
        }

        if (headers.GroupBy(header => header.Trim(), StringComparer.OrdinalIgnoreCase).Any(group => group.Count() > 1))
        {
            findings.Add(new ReconciliationFinding(1, null, ReconciliationFindingType.MalformedRow,
                "The CSV header contains duplicate column names."));
            return rows;
        }

        var indices = headers.Select((header, index) => new { Name = header.Trim(), Index = index })
            .ToDictionary(item => item.Name, item => item.Index, StringComparer.OrdinalIgnoreCase);
        if (!indices.TryGetValue("reference", out var referenceIndex)
            || !indices.TryGetValue("amount", out var amountIndex)
            || !indices.TryGetValue("status", out var statusIndex))
        {
            findings.Add(new ReconciliationFinding(1, null, ReconciliationFindingType.MalformedRow,
                "The CSV header must contain reference, amount and status columns."));
            return rows;
        }

        while (!parser.EndOfData)
        {
            var lineNumber = checked((int)parser.LineNumber);
            string[]? fields;
            try
            {
                fields = parser.ReadFields();
            }
            catch (MalformedLineException)
            {
                findings.Add(new ReconciliationFinding(lineNumber, null, ReconciliationFindingType.MalformedRow, "The CSV row is malformed."));
                continue;
            }
            if (fields is null || fields.Length != headers.Length)
            {
                findings.Add(new ReconciliationFinding(lineNumber, null, ReconciliationFindingType.MalformedRow,
                    "The CSV row has a different number of columns than the header."));
                continue;
            }

            if (!MatchesBatch(upload, indices, fields))
            {
                findings.Add(new ReconciliationFinding(lineNumber, null, ReconciliationFindingType.MalformedRow,
                    "Row biller or date does not match the batch."));
                continue;
            }

            var reference = fields[referenceIndex].Trim();
            var statusText = fields[statusIndex].Trim();
            if (string.IsNullOrWhiteSpace(reference) || reference.Length > 120
                || !TryParseSettlementAmount(fields[amountIndex], out var amount))
            {
                findings.Add(new ReconciliationFinding(lineNumber, null, ReconciliationFindingType.MalformedRow,
                    "Expected a reference up to 120 characters and a positive amount in EGP with at most two decimal places."));
                continue;
            }

            var outcome = statusText.ToLowerInvariant() switch
            {
                "paid" => BillerOutcome.Confirmed,
                "failed" => BillerOutcome.Refused,
                _ => BillerOutcome.Inconclusive
            };
            if (outcome == BillerOutcome.Inconclusive)
            {
                findings.Add(new ReconciliationFinding(lineNumber, reference, ReconciliationFindingType.MalformedRow,
                    "The status must be paid or failed."));
                continue;
            }
            rows.Add(new SettlementRow(lineNumber, reference, amount, outcome));
        }
        return rows;
    }
}


public sealed class ReconciliationPaymentSnapshot
{
    public Guid EventId { get; set; }
    public Guid PaymentId { get; set; }
    public string Reference { get; set; } = string.Empty;
    public string BillerCode { get; set; } = string.Empty;
    public string ServiceCode { get; set; } = string.Empty;
    public PaymentState State { get; set; }
    public decimal Amount { get; set; }
    public decimal Fee { get; set; }
    public DateOnly PaymentDate { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
}

public sealed class ReconciliationPaymentSnapshotConfiguration : IEntityTypeConfiguration<ReconciliationPaymentSnapshot>
{
    public void Configure(EntityTypeBuilder<ReconciliationPaymentSnapshot> builder)
    {
        builder.ToTable("reconciliation_payment_events");
        builder.HasKey(item => item.EventId);
        builder.HasIndex(item => new { item.PaymentId, item.OccurredAt });
        builder.HasIndex(item => item.Reference);
        builder.Property(item => item.Reference).HasMaxLength(120).IsRequired();
        builder.Property(item => item.BillerCode).HasMaxLength(80).IsRequired();
        builder.Property(item => item.ServiceCode).HasMaxLength(80).IsRequired();
        builder.Property(item => item.State).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.Amount).HasPrecision(18, 2);
        builder.Property(item => item.Fee).HasPrecision(18, 2);
        builder.Property(item => item.PaymentDate).HasColumnType("date");
        builder.Property(item => item.OccurredAt).HasColumnType("datetimeoffset");
    }
}

public sealed class ReconciliationPaymentEventConsumer(PayLinkDbContext dbContext) : IPaymentEventConsumer
{
    public async Task ConsumeAsync(PaymentEvent message, CancellationToken cancellationToken)
    {
        if (await dbContext.Set<ReconciliationPaymentSnapshot>().AnyAsync(item => item.EventId == message.EventId, cancellationToken))
            return;
        dbContext.Set<ReconciliationPaymentSnapshot>().Add(CreateSnapshot(message));
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static readonly TimeZoneInfo Cairo = TimeZoneInfo.FindSystemTimeZoneById("Egypt Standard Time");

    public static ReconciliationPaymentSnapshot CreateSnapshot(PaymentEvent message) => new()
    {
        EventId = message.EventId,
        PaymentId = message.Payment.Order.PaymentId,
        Reference = message.Payment.Order.Reference,
        BillerCode = message.Payment.Order.BillerCode,
        ServiceCode = message.Payment.Order.ServiceCode,
        State = message.Payment.State,
        Amount = message.Payment.Order.Price.Amount,
        Fee = message.Payment.Order.Price.Fee,
        PaymentDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(message.Payment.At, Cairo).DateTime),
        OccurredAt = message.Payment.At
    };
}
