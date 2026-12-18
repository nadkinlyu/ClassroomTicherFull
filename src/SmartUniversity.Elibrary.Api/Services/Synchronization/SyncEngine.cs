using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SmartUniversity.Elibrary.Api.Data;
using SmartUniversity.Elibrary.Api.DTOs;
using SmartUniversity.Elibrary.Api.Models;
using SmartUniversity.Elibrary.Api.Services.Integration;
using SmartUniversity.Elibrary.Api.Services.Parsing;
using SmartUniversity.Elibrary.Api.Services.Providers;
using SmartUniversity.Elibrary.Api.Services.Security;

namespace SmartUniversity.Elibrary.Api.Services.Synchronization;

public sealed class SyncEngine
{
    private readonly ElibraryDbContext _db;
    private readonly IElibraryProviderFactory _providers;
    private readonly PublicationNormalizer _normalizer;
    private readonly ICredentialProtector _protector;
    private readonly IScienceDeliveryClient _science;
    private readonly ILogger<SyncEngine> _logger;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public SyncEngine(
        ElibraryDbContext db,
        IElibraryProviderFactory providers,
        PublicationNormalizer normalizer,
        ICredentialProtector protector,
        IScienceDeliveryClient science,
        ILogger<SyncEngine> logger,
        IHttpContextAccessor httpContextAccessor)
    {
        _db = db;
        _providers = providers;
        _normalizer = normalizer;
        _protector = protector;
        _science = science;
        _logger = logger;
        _httpContextAccessor = httpContextAccessor;
    }

    public async Task ProcessJobAsync(Guid jobId, Stream? importStream = null, string? importFileName = null, CancellationToken cancellationToken = default)
    {
        var job = await _db.SyncJobs
            .Include(x => x.ExternalAccount)!.ThenInclude(x => x!.AuthorProfile)
            .Include(x => x.ExternalAccount)!.ThenInclude(x => x!.AuthSessions)
            .FirstOrDefaultAsync(x => x.Id == jobId, cancellationToken);
        if (job?.ExternalAccount is null)
        {
            return;
        }

        if (job.Status is SyncJobStatuses.Completed or SyncJobStatuses.Cancelled)
        {
            return;
        }

        var account = job.ExternalAccount;
        job.Status = SyncJobStatuses.Running;
        job.StartedAt ??= DateTime.UtcNow;
        job.CurrentStage = SyncStages.CheckingConnection;
        await _db.SaveChangesAsync(cancellationToken);

        var history = await _db.SyncHistories.FirstOrDefaultAsync(x => x.SyncJobId == job.Id, cancellationToken);
        if (history is null)
        {
            history = new SyncHistory
            {
                Id = Guid.NewGuid(),
                SyncJobId = job.Id,
                TeacherId = job.TeacherId,
                StartedAt = DateTime.UtcNow,
                ResultStatus = SyncJobStatuses.Running
            };
            _db.SyncHistories.Add(history);
            await _db.SaveChangesAsync(cancellationToken);
        }

        try
        {
            var provider = _providers.Get(account.ProviderType);
            var session = BuildSession(account, importStream, importFileName);
            var check = await provider.CheckSessionAsync(session, cancellationToken);
            if (!check.Success)
            {
                account.ConnectionStatus = check.Status;
                account.LastError = check.ErrorMessage;
                Fail(job, history, check.ErrorMessage ?? "Ошибка проверки подключения.");
                await _db.SaveChangesAsync(cancellationToken);
                return;
            }

            job.CurrentStage = SyncStages.FetchingPublications;
            await _db.SaveChangesAsync(cancellationToken);

            var publications = await provider.GetPublicationsAsync(session, cancellationToken);
            publications = publications.Select(_normalizer.Normalize).ToList();

            job.CurrentStage = SyncStages.Processing;
            await _db.SaveChangesAsync(cancellationToken);

            var existing = await _db.ImportedPublications
                .Where(x => x.ExternalAccountId == account.Id)
                .ToDictionaryAsync(x => x.ExternalPublicationId, cancellationToken);

            var now = DateTime.UtcNow;
            var newCount = 0;
            var changedCount = 0;
            var unchangedCount = 0;
            var changedOrNew = new List<ProviderPublication>();

            foreach (var publication in publications)
            {
                var hash = _normalizer.ComputeHash(publication);
                var normalized = _normalizer.ToNormalizedJson(publication);
                if (!existing.TryGetValue(publication.ExternalId, out var row))
                {
                    row = new ImportedPublication
                    {
                        Id = Guid.NewGuid(),
                        ExternalAccountId = account.Id,
                        ExternalPublicationId = publication.ExternalId,
                        FirstImportedAt = now
                    };
                    _db.ImportedPublications.Add(row);
                    newCount++;
                    changedOrNew.Add(publication);
                }
                else if (!string.Equals(row.ContentHash, hash, StringComparison.Ordinal))
                {
                    changedCount++;
                    changedOrNew.Add(publication);
                }
                else
                {
                    unchangedCount++;
                }

                row.DOI = publication.Doi;
                row.EDN = publication.Edn;
                row.Title = publication.Title;
                row.PublicationYear = publication.Year;
                row.PublicationType = publication.PublicationType;
                row.RawData = publication.RawPayload;
                row.NormalizedData = normalized;
                row.ContentHash = hash;
                row.LastImportedAt = now;
            }

            job.CurrentStage = SyncStages.DetectingChanges;
            history.ReceivedCount = publications.Count;
            history.NewCount = newCount;
            history.ChangedCount = changedCount;
            history.UnchangedCount = unchangedCount;
            history.ErrorCount = 0;
            await _db.SaveChangesAsync(cancellationToken);

            var metrics = await provider.GetMetricsAsync(session, cancellationToken);
            var oldMetrics = await _db.AuthorMetrics.Where(x => x.ExternalAccountId == account.Id).ToListAsync(cancellationToken);
            _db.AuthorMetrics.RemoveRange(oldMetrics);
            foreach (var metric in metrics)
            {
                _db.AuthorMetrics.Add(new AuthorMetricSnapshot
                {
                    Id = Guid.NewGuid(),
                    ExternalAccountId = account.Id,
                    Name = metric.Name,
                    Value = metric.Value,
                    Source = metric.Source,
                    ObtainedAt = now
                });
            }

            job.CurrentStage = SyncStages.DeliveringToScience;
            await _db.SaveChangesAsync(cancellationToken);

            var payloadPublications = changedOrNew.Count > 0 ? changedOrNew : publications.Take(0).ToList();
            // Always deliver full current snapshot for first sync / file import; otherwise only new/changed.
            if (newCount + changedCount == publications.Count || job.TriggerType == TriggerTypes.FileImport || job.TriggerType == TriggerTypes.Connect)
            {
                payloadPublications = publications.ToList();
            }
            else if (payloadPublications.Count == 0)
            {
                payloadPublications = [];
            }

            var batchId = $"elibrary-{job.Id:N}";
            var batchDto = new ScienceImportBatchDto
            {
                SchemaVersion = "1.0",
                ImportBatchId = batchId,
                Source = "eLibrary",
                TeacherId = null,
                ImportedAt = now,
                Publications = payloadPublications.Select(_normalizer.ToScienceDto).ToList()
            };

            var delivery = await _db.DeliveryBatches.FirstOrDefaultAsync(x => x.SyncJobId == job.Id && x.ExternalBatchId == batchId, cancellationToken);
            if (delivery is null)
            {
                delivery = new DeliveryBatch
                {
                    Id = Guid.NewGuid(),
                    SyncJobId = job.Id,
                    ExternalBatchId = batchId,
                    Payload = JsonSerializer.Serialize(batchDto),
                    DeliveryStatus = DeliveryStatuses.Pending,
                    CreatedAt = now
                };
                _db.DeliveryBatches.Add(delivery);
                await _db.SaveChangesAsync(cancellationToken);
            }

            await DeliverBatchAsync(delivery, cancellationToken);

            if (delivery.DeliveryStatus == DeliveryStatuses.Delivered)
            {
                job.Status = SyncJobStatuses.Completed;
                job.CurrentStage = SyncStages.Completed;
                job.CompletedAt = DateTime.UtcNow;
                job.ErrorMessage = null;
                history.CompletedAt = job.CompletedAt;
                history.ResultStatus = SyncJobStatuses.Completed;
                account.LastSuccessfulLoginAt = DateTime.UtcNow;
                account.ConnectionStatus = ConnectionStatuses.Connected;
                account.LastError = null;

                var settings = await _db.SyncSettings.FirstOrDefaultAsync(x => x.TeacherId == job.TeacherId, cancellationToken);
                if (settings is not null)
                {
                    settings.LastSyncAt = DateTime.UtcNow;
                    settings.NextSyncAt = ComputeNext(settings);
                }
            }
            else
            {
                // Publications are saved; delivery will be retried by worker.
                job.Status = SyncJobStatuses.Completed;
                job.CurrentStage = SyncStages.Completed;
                job.CompletedAt = DateTime.UtcNow;
                job.ErrorMessage = delivery.LastError;
                history.CompletedAt = job.CompletedAt;
                history.ResultStatus = "CompletedWithDeliveryPending";
            }

            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка синхронизации {JobId}", job.Id);
            account.LastError = ex.Message;
            Fail(job, history, FriendlyError(ex));
            await _db.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task DeliverBatchAsync(DeliveryBatch delivery, CancellationToken cancellationToken)
    {
        var batch = JsonSerializer.Deserialize<ScienceImportBatchDto>(delivery.Payload)
            ?? throw new InvalidOperationException("Некорректный payload пакета доставки.");
        var token = ExtractBearer();
        delivery.AttemptCount++;
        var (ok, result, error, raw) = await _science.DeliverAsync(batch, token, cancellationToken);
        if (ok)
        {
            delivery.DeliveryStatus = DeliveryStatuses.Delivered;
            delivery.DeliveredAt = DateTime.UtcNow;
            delivery.LastError = null;
            delivery.ResponseData = raw;
        }
        else
        {
            delivery.DeliveryStatus = DeliveryStatuses.Failed;
            delivery.LastError = error;
            delivery.ResponseData = raw;
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    private ProviderSession BuildSession(ExternalAccount account, Stream? importStream, string? importFileName)
    {
        string? password = null;
        if (!string.IsNullOrWhiteSpace(account.EncryptedCredentials))
        {
            try
            {
                password = _protector.Unprotect(account.EncryptedCredentials);
            }
            catch
            {
                password = null;
            }
        }

        byte[]? sessionData = null;
        var active = account.AuthSessions.Where(x => !x.IsRevoked).OrderByDescending(x => x.CreatedAt).FirstOrDefault();
        if (active is not null)
        {
            try
            {
                sessionData = _protector.UnprotectBytes(active.EncryptedSessionData);
                active.LastUsedAt = DateTime.UtcNow;
            }
            catch
            {
                sessionData = null;
            }
        }

        return new ProviderSession
        {
            Login = account.Login,
            Password = password,
            SessionData = sessionData,
            AuthorId = account.AuthorProfile?.AuthorId,
            ImportStream = importStream,
            ImportFileName = importFileName
        };
    }

    private string? ExtractBearer()
    {
        var header = _httpContextAccessor.HttpContext?.Request.Headers.Authorization.ToString();
        if (string.IsNullOrWhiteSpace(header) || !header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return header["Bearer ".Length..].Trim();
    }

    private static void Fail(SyncJob job, SyncHistory history, string message)
    {
        job.Status = SyncJobStatuses.Failed;
        job.CompletedAt = DateTime.UtcNow;
        job.ErrorMessage = message;
        history.CompletedAt = job.CompletedAt;
        history.ResultStatus = SyncJobStatuses.Failed;
        history.ErrorCount = Math.Max(1, history.ErrorCount);
    }

    private static string FriendlyError(Exception ex) => ex.Message switch
    {
        var m when m.Contains("CAPTCHA", StringComparison.OrdinalIgnoreCase) => m,
        var m when m.Contains("Science", StringComparison.OrdinalIgnoreCase) => m,
        var m when m.Contains("выгруз", StringComparison.OrdinalIgnoreCase) => m,
        _ => "Не удалось выполнить синхронизацию."
    };

    public static DateTime? ComputeNext(SyncSetting settings)
    {
        if (!settings.AutoSyncEnabled || settings.SyncInterval == SyncIntervals.Manual)
        {
            return null;
        }

        return settings.SyncInterval switch
        {
            SyncIntervals.Weekly => DateTime.UtcNow.AddDays(7),
            SyncIntervals.Monthly => DateTime.UtcNow.AddDays(30),
            _ => null
        };
    }
}
