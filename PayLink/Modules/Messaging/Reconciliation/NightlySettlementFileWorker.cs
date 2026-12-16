using System.Globalization;
using Microsoft.Extensions.Options;

namespace PayLink.Modules.Messaging.Reconciliation;

public sealed class ReconciliationScheduleOptions
{
    public string DropFolder { get; set; } = string.Empty;
    public string RunAtUtc { get; set; } = "02:00";
}

public sealed class NightlySettlementFileWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<ReconciliationScheduleOptions> options,
    TimeProvider timeProvider,
    ILogger<NightlySettlementFileWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (string.IsNullOrWhiteSpace(options.Value.DropFolder))
        {
            logger.LogWarning("Nightly reconciliation is enabled without a settlement drop folder.");
            return;
        }

        var runAt = TimeOnly.ParseExact(options.Value.RunAtUtc, "HH:mm", CultureInfo.InvariantCulture);
        while (!stoppingToken.IsCancellationRequested)
        {
            var now = timeProvider.GetUtcNow();
            var nextRun = new DateTimeOffset(DateTime.SpecifyKind(now.UtcDateTime.Date.Add(runAt.ToTimeSpan()), DateTimeKind.Utc));
            if (nextRun <= now)
                nextRun = nextRun.AddDays(1);
            await Task.Delay(nextRun - now, timeProvider, stoppingToken);

            try
            {
                await ProcessDropFolderAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "The nightly settlement file scan failed.");
            }
        }
    }

    private async Task ProcessDropFolderAsync(CancellationToken cancellationToken)
    {
        var dropFolder = Path.GetFullPath(options.Value.DropFolder);
        if (!Directory.Exists(dropFolder))
            return;

        foreach (var path in Directory.EnumerateFiles(dropFolder, "*.csv", SearchOption.TopDirectoryOnly))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var stem = Path.GetFileNameWithoutExtension(path);
            var separator = stem.LastIndexOf('_');
            if (separator <= 0 || !DateOnly.TryParseExact(stem[(separator + 1)..], "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var settlementDate))
            {
                logger.LogWarning("Skipping settlement file with an invalid name: {FileName}", Path.GetFileName(path));
                continue;
            }

            var billerCode = stem[..separator];
            var isComplete = File.Exists(path + ".complete");
            try
            {
                using var reader = new StreamReader(path);
                var csv = await reader.ReadToEndAsync(cancellationToken);
                using var scope = scopeFactory.CreateScope();
                var reconciliation = scope.ServiceProvider.GetRequiredService<IReconciliationService>();
                var report = await reconciliation.ReconcileAsync(
                    new SettlementUpload(billerCode, settlementDate, isComplete, csv), cancellationToken);
                Archive(path, report.Id, isComplete);
                logger.LogInformation("Processed settlement file for {BillerCode} on {SettlementDate}; report {ReportId} has {FindingCount} findings.",
                    billerCode, settlementDate, report.Id, report.Findings.Count);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Settlement file {FileName} remains in the drop folder for retry.", Path.GetFileName(path));
            }
        }
    }

    private static void Archive(string csvPath, Guid reportId, bool hadCompletionMarker)
    {
        var archive = Path.Combine(Path.GetDirectoryName(csvPath)!, "processed");
        Directory.CreateDirectory(archive);
        var destination = Path.Combine(archive, $"{Path.GetFileNameWithoutExtension(csvPath)}_{reportId:N}_{Guid.NewGuid():N}.csv");
        File.Move(csvPath, destination);
        var marker = csvPath + ".complete";
        if (hadCompletionMarker && File.Exists(marker))
            File.Move(marker, destination + ".complete");
    }
}

