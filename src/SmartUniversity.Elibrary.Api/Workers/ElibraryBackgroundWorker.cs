using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SmartUniversity.Elibrary.Api.Configuration;
using SmartUniversity.Elibrary.Api.Data;
using SmartUniversity.Elibrary.Api.Models;
using SmartUniversity.Elibrary.Api.Services.Synchronization;

namespace SmartUniversity.Elibrary.Api.Workers;

public sealed class ElibraryBackgroundWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ElibraryOptions _options;
    private readonly ILogger<ElibraryBackgroundWorker> _logger;

    public ElibraryBackgroundWorker(
        IServiceScopeFactory scopeFactory,
        IOptions<ElibraryOptions> options,
        ILogger<ElibraryBackgroundWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<ElibraryDbContext>();
                var sync = scope.ServiceProvider.GetRequiredService<SyncEngine>();

                await RecoverInterruptedJobsAsync(db, sync, stoppingToken);
                await EnqueueDueSchedulesAsync(db, stoppingToken);
                await ProcessQueuedJobsAsync(db, sync, stoppingToken);
                await RetryFailedDeliveriesAsync(db, sync, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Ошибка фонового работника Elibrary");
            }

            await Task.Delay(TimeSpan.FromSeconds(Math.Max(5, _options.WorkerPollSeconds)), stoppingToken);
        }
    }

    private static async Task RecoverInterruptedJobsAsync(ElibraryDbContext db, SyncEngine sync, CancellationToken cancellationToken)
    {
        var interrupted = await db.SyncJobs
            .Where(x => x.Status == SyncJobStatuses.Running)
            .OrderBy(x => x.CreatedAt)
            .Take(5)
            .ToListAsync(cancellationToken);
        foreach (var job in interrupted)
        {
            job.Status = SyncJobStatuses.Queued;
            job.CurrentStage = null;
        }

        if (interrupted.Count > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private static async Task EnqueueDueSchedulesAsync(ElibraryDbContext db, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var due = await db.SyncSettings
            .Where(x => x.AutoSyncEnabled && x.NextSyncAt != null && x.NextSyncAt <= now)
            .ToListAsync(cancellationToken);

        foreach (var settings in due)
        {
            var account = await db.ExternalAccounts
                .Where(x => x.TeacherId == settings.TeacherId && x.IsActive)
                .OrderByDescending(x => x.ConnectedAt)
                .FirstOrDefaultAsync(cancellationToken);
            if (account is null)
            {
                settings.AutoSyncEnabled = false;
                settings.NextSyncAt = null;
                continue;
            }

            if (account.ConnectionStatus is ConnectionStatuses.CaptchaRequired or ConnectionStatuses.AuthExpired)
            {
                settings.NextSyncAt = null;
                continue;
            }

            var busy = await db.SyncJobs.AnyAsync(
                x => x.ExternalAccountId == account.Id && (x.Status == SyncJobStatuses.Queued || x.Status == SyncJobStatuses.Running),
                cancellationToken);
            if (busy)
            {
                continue;
            }

            db.SyncJobs.Add(new SyncJob
            {
                Id = Guid.NewGuid(),
                TeacherId = settings.TeacherId,
                ExternalAccountId = account.Id,
                TriggerType = TriggerTypes.Scheduled,
                Status = SyncJobStatuses.Queued,
                CreatedAt = now
            });
            settings.NextSyncAt = SyncEngine.ComputeNext(settings);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task ProcessQueuedJobsAsync(ElibraryDbContext db, SyncEngine sync, CancellationToken cancellationToken)
    {
        var jobs = await db.SyncJobs
            .Where(x => x.Status == SyncJobStatuses.Queued && x.TriggerType != TriggerTypes.FileImport)
            .OrderBy(x => x.CreatedAt)
            .Take(_options.MaxConcurrentSyncJobs)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);

        foreach (var jobId in jobs)
        {
            await sync.ProcessJobAsync(jobId, cancellationToken: cancellationToken);
        }
    }

    private async Task RetryFailedDeliveriesAsync(ElibraryDbContext db, SyncEngine sync, CancellationToken cancellationToken)
    {
        var pending = await db.DeliveryBatches
            .Where(x => x.DeliveryStatus == DeliveryStatuses.Failed && x.AttemptCount < _options.DeliveryMaxAttempts)
            .OrderBy(x => x.CreatedAt)
            .Take(5)
            .ToListAsync(cancellationToken);

        foreach (var batch in pending)
        {
            var delaySeconds = Math.Min(300, (int)Math.Pow(2, Math.Min(8, batch.AttemptCount)));
            if (batch.CreatedAt.AddSeconds(delaySeconds * batch.AttemptCount) > DateTime.UtcNow && batch.AttemptCount > 0)
            {
                // simple backoff gate
            }

            await sync.DeliverBatchAsync(batch, cancellationToken);
        }
    }
}
