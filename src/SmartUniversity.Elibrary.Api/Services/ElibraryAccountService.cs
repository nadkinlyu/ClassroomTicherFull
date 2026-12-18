using Microsoft.EntityFrameworkCore;
using SmartUniversity.Elibrary.Api.Data;
using SmartUniversity.Elibrary.Api.DTOs;
using SmartUniversity.Elibrary.Api.Models;
using SmartUniversity.Elibrary.Api.Services.Providers;
using SmartUniversity.Elibrary.Api.Services.Security;
using SmartUniversity.Elibrary.Api.Services.Synchronization;

namespace SmartUniversity.Elibrary.Api.Services;

public sealed class ElibraryAccountService
{
    private readonly ElibraryDbContext _db;
    private readonly IElibraryProviderFactory _providers;
    private readonly ICredentialProtector _protector;
    private readonly SyncEngine _sync;

    public ElibraryAccountService(
        ElibraryDbContext db,
        IElibraryProviderFactory providers,
        ICredentialProtector protector,
        SyncEngine sync)
    {
        _db = db;
        _providers = providers;
        _protector = protector;
        _sync = sync;
    }

    public async Task<(int Status, AccountDto? Account, string? Title, string? Detail)> ConnectAsync(
        string teacherId,
        ConnectRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Login))
        {
            return (400, null, "Некорректный запрос", "Укажите логин eLIBRARY.");
        }

        var providerType = string.IsNullOrWhiteSpace(request.ProviderType) ? ProviderTypes.Mock : request.ProviderType.Trim();
        var provider = _providers.Get(providerType);
        var auth = await provider.AuthenticateAsync(new ProviderCredentials
        {
            Login = request.Login.Trim(),
            Password = request.Password
        }, cancellationToken);

        if (!auth.Success)
        {
            return (400, null, "Подключение не выполнено", auth.ErrorMessage ?? "Не удалось подключить аккаунт.");
        }

        var existing = await ActiveAccountQuery(teacherId).FirstOrDefaultAsync(cancellationToken);
        if (existing is not null)
        {
            await DisconnectInternalAsync(existing, cancellationToken);
        }

        var now = DateTime.UtcNow;
        var account = new ExternalAccount
        {
            Id = Guid.NewGuid(),
            TeacherId = teacherId,
            Login = request.Login.Trim(),
            ProviderType = provider.ProviderType,
            ConnectionStatus = ConnectionStatuses.Connected,
            IsActive = true,
            ConnectedAt = now,
            LastSuccessfulLoginAt = now,
            EncryptedCredentials = request.StoreCredentials && !string.IsNullOrEmpty(request.Password)
                ? _protector.Protect(request.Password)
                : null
        };
        _db.ExternalAccounts.Add(account);

        if (auth.Author is not null)
        {
            _db.AuthorProfiles.Add(new AuthorProfile
            {
                Id = Guid.NewGuid(),
                ExternalAccountId = account.Id,
                AuthorId = auth.Author.AuthorId,
                SpinCode = auth.Author.SpinCode,
                Orcid = auth.Author.Orcid,
                FullName = auth.Author.FullName,
                Organization = auth.Author.Organization,
                ProfileUrl = auth.Author.ProfileUrl,
                UpdatedAt = now
            });
        }

        if (auth.SessionData is { Length: > 0 })
        {
            _db.AuthSessions.Add(new AuthSession
            {
                Id = Guid.NewGuid(),
                ExternalAccountId = account.Id,
                EncryptedSessionData = _protector.ProtectBytes(auth.SessionData),
                CreatedAt = now,
                ExpiresAt = auth.ExpiresAt,
                LastUsedAt = now
            });
        }

        var settings = await _db.SyncSettings.FirstOrDefaultAsync(x => x.TeacherId == teacherId, cancellationToken);
        if (settings is null)
        {
            settings = new SyncSetting
            {
                Id = Guid.NewGuid(),
                TeacherId = teacherId,
                AutoSyncEnabled = false,
                SyncInterval = SyncIntervals.Manual
            };
            _db.SyncSettings.Add(settings);
        }

        await _db.SaveChangesAsync(cancellationToken);

        var job = await EnqueueSyncAsync(teacherId, account.Id, TriggerTypes.Connect, cancellationToken);
        await _sync.ProcessJobAsync(job.Id, cancellationToken: cancellationToken);

        var dto = await GetAccountAsync(teacherId, cancellationToken);
        return (200, dto, null, null);
    }

    public async Task<AccountDto?> GetAccountAsync(string teacherId, CancellationToken cancellationToken)
    {
        var account = await ActiveAccountQuery(teacherId)
            .Include(x => x.Publications)
            .FirstOrDefaultAsync(cancellationToken);
        if (account is null)
        {
            return null;
        }

        var settings = await _db.SyncSettings.AsNoTracking().FirstOrDefaultAsync(x => x.TeacherId == teacherId, cancellationToken);
        return new AccountDto
        {
            AccountId = account.Id,
            Login = account.Login,
            ProviderType = account.ProviderType,
            ConnectionStatus = account.ConnectionStatus,
            IsActive = account.IsActive,
            ConnectedAt = account.ConnectedAt,
            LastSuccessfulLoginAt = account.LastSuccessfulLoginAt,
            LastError = account.LastError,
            PublicationCount = account.Publications.Count,
            LastSyncAt = settings?.LastSyncAt,
            NextSyncAt = settings?.NextSyncAt
        };
    }

    public async Task<(int Status, string? Title, string? Detail)> DisconnectAsync(string teacherId, CancellationToken cancellationToken)
    {
        var account = await ActiveAccountQuery(teacherId)
            .Include(x => x.AuthSessions)
            .FirstOrDefaultAsync(cancellationToken);
        if (account is null)
        {
            return (404, "Не найдено", "Подключённый аккаунт eLIBRARY не найден.");
        }

        await DisconnectInternalAsync(account, cancellationToken);
        return (204, null, null);
    }

    public async Task<CheckConnectionDto> CheckAsync(string teacherId, CancellationToken cancellationToken)
    {
        var account = await ActiveAccountQuery(teacherId)
            .Include(x => x.AuthorProfile)
            .Include(x => x.AuthSessions)
            .FirstOrDefaultAsync(cancellationToken);
        if (account is null)
        {
            return new CheckConnectionDto
            {
                Ok = false,
                ConnectionStatus = ConnectionStatuses.Disconnected,
                Message = "Аккаунт eLIBRARY не подключён."
            };
        }

        var provider = _providers.Get(account.ProviderType);
        string? password = null;
        if (!string.IsNullOrWhiteSpace(account.EncryptedCredentials))
        {
            try { password = _protector.Unprotect(account.EncryptedCredentials); }
            catch { /* ignore */ }
        }

        byte[]? sessionData = null;
        var session = account.AuthSessions.Where(x => !x.IsRevoked).OrderByDescending(x => x.CreatedAt).FirstOrDefault();
        if (session is not null)
        {
            try { sessionData = _protector.UnprotectBytes(session.EncryptedSessionData); }
            catch { /* ignore */ }
        }

        var result = await provider.CheckSessionAsync(new ProviderSession
        {
            Login = account.Login,
            Password = password,
            SessionData = sessionData,
            AuthorId = account.AuthorProfile?.AuthorId
        }, cancellationToken);

        account.ConnectionStatus = result.Status;
        account.LastError = result.Success ? null : result.ErrorMessage;
        if (result.Success)
        {
            account.LastSuccessfulLoginAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(cancellationToken);

        return new CheckConnectionDto
        {
            Ok = result.Success,
            ConnectionStatus = result.Status,
            Message = result.ErrorMessage,
            Author = account.AuthorProfile is null ? null : MapAuthor(account.AuthorProfile)
        };
    }

    public async Task<AuthorDto?> GetAuthorAsync(string teacherId, CancellationToken cancellationToken)
    {
        var account = await ActiveAccountQuery(teacherId).Include(x => x.AuthorProfile).FirstOrDefaultAsync(cancellationToken);
        return account?.AuthorProfile is null ? null : MapAuthor(account.AuthorProfile);
    }

    public async Task<List<MetricDto>> GetMetricsAsync(string teacherId, CancellationToken cancellationToken)
    {
        var account = await ActiveAccountQuery(teacherId).FirstOrDefaultAsync(cancellationToken);
        if (account is null)
        {
            return [];
        }

        return await _db.AuthorMetrics.AsNoTracking()
            .Where(x => x.ExternalAccountId == account.Id)
            .OrderBy(x => x.Name)
            .Select(x => new MetricDto
            {
                Name = x.Name,
                Value = x.Value,
                Source = x.Source,
                ObtainedAt = x.ObtainedAt
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<(int Status, SyncJobDto? Job, string? Title, string? Detail)> StartSyncAsync(
        string teacherId,
        string triggerType,
        CancellationToken cancellationToken)
    {
        var account = await ActiveAccountQuery(teacherId).FirstOrDefaultAsync(cancellationToken);
        if (account is null)
        {
            return (404, null, "Не найдено", "Подключённый аккаунт eLIBRARY не найден.");
        }

        if (account.ConnectionStatus is ConnectionStatuses.CaptchaRequired or ConnectionStatuses.AuthExpired)
        {
            return (409, null, "Требуется повторное подключение", account.LastError ?? "Автоматическая синхронизация остановлена.");
        }

        var running = await _db.SyncJobs.AnyAsync(
            x => x.ExternalAccountId == account.Id && (x.Status == SyncJobStatuses.Queued || x.Status == SyncJobStatuses.Running),
            cancellationToken);
        if (running)
        {
            return (409, null, "Синхронизация уже выполняется", "Дождитесь завершения текущего задания.");
        }

        var job = await EnqueueSyncAsync(teacherId, account.Id, triggerType, cancellationToken);
        await _sync.ProcessJobAsync(job.Id, cancellationToken: cancellationToken);
        return (202, await MapJobAsync(job.Id, cancellationToken), null, null);
    }

    public async Task<SyncJobDto?> GetJobAsync(string teacherId, Guid id, CancellationToken cancellationToken)
    {
        var job = await _db.SyncJobs.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.TeacherId == teacherId, cancellationToken);
        return job is null ? null : await MapJobAsync(job.Id, cancellationToken);
    }

    public async Task<List<SyncHistoryDto>> GetHistoryAsync(string teacherId, CancellationToken cancellationToken)
    {
        var rows = await _db.SyncHistories.AsNoTracking()
            .Where(x => x.TeacherId == teacherId)
            .OrderByDescending(x => x.StartedAt)
            .Take(100)
            .ToListAsync(cancellationToken);
        var jobIds = rows.Select(x => x.SyncJobId).ToList();
        var jobs = await _db.SyncJobs.AsNoTracking().Where(x => jobIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, cancellationToken);
        var deliveries = await _db.DeliveryBatches.AsNoTracking()
            .Where(x => jobIds.Contains(x.SyncJobId))
            .GroupBy(x => x.SyncJobId)
            .Select(g => new { JobId = g.Key, Status = g.OrderByDescending(x => x.CreatedAt).Select(x => x.DeliveryStatus).First() })
            .ToDictionaryAsync(x => x.JobId, x => x.Status, cancellationToken);

        return rows.Select(x => new SyncHistoryDto
        {
            Id = x.Id,
            SyncJobId = x.SyncJobId,
            StartedAt = x.StartedAt,
            CompletedAt = x.CompletedAt,
            ReceivedCount = x.ReceivedCount,
            NewCount = x.NewCount,
            ChangedCount = x.ChangedCount,
            UnchangedCount = x.UnchangedCount,
            ErrorCount = x.ErrorCount,
            ResultStatus = x.ResultStatus,
            TriggerType = jobs.TryGetValue(x.SyncJobId, out var job) ? job.TriggerType : null,
            DeliveryStatus = deliveries.TryGetValue(x.SyncJobId, out var status) ? status : null
        }).ToList();
    }

    public async Task<SyncSettingsDto> GetSettingsAsync(string teacherId, CancellationToken cancellationToken)
    {
        var settings = await EnsureSettingsAsync(teacherId, cancellationToken);
        return MapSettings(settings);
    }

    public async Task<SyncSettingsDto> UpdateSettingsAsync(string teacherId, UpdateSyncSettingsRequest request, CancellationToken cancellationToken)
    {
        var settings = await EnsureSettingsAsync(teacherId, cancellationToken);
        var interval = string.IsNullOrWhiteSpace(request.SyncInterval) ? SyncIntervals.Manual : request.SyncInterval.Trim();
        if (interval is not (SyncIntervals.Manual or SyncIntervals.Weekly or SyncIntervals.Monthly))
        {
            interval = SyncIntervals.Manual;
        }

        settings.AutoSyncEnabled = request.AutoSyncEnabled && interval != SyncIntervals.Manual;
        settings.SyncInterval = interval;
        settings.NextSyncAt = SyncEngine.ComputeNext(settings);
        await _db.SaveChangesAsync(cancellationToken);
        return MapSettings(settings);
    }

    public async Task<(int Status, ImportFileResultDto? Result, string? Title, string? Detail)> ImportFileAsync(
        string teacherId,
        Stream stream,
        string fileName,
        CancellationToken cancellationToken)
    {
        var account = await ActiveAccountQuery(teacherId).FirstOrDefaultAsync(cancellationToken);
        if (account is null)
        {
            // Auto-create a file-provider account for import-only flow.
            account = new ExternalAccount
            {
                Id = Guid.NewGuid(),
                TeacherId = teacherId,
                Login = "file-import",
                ProviderType = ProviderTypes.File,
                ConnectionStatus = ConnectionStatuses.Connected,
                IsActive = true,
                ConnectedAt = DateTime.UtcNow,
                LastSuccessfulLoginAt = DateTime.UtcNow
            };
            _db.ExternalAccounts.Add(account);
            _db.AuthorProfiles.Add(new AuthorProfile
            {
                Id = Guid.NewGuid(),
                ExternalAccountId = account.Id,
                AuthorId = "file-import",
                FullName = "Импорт из файла",
                UpdatedAt = DateTime.UtcNow
            });
            await EnsureSettingsAsync(teacherId, cancellationToken);
            await _db.SaveChangesAsync(cancellationToken);
        }
        else
        {
            account.ProviderType = ProviderTypes.File;
            await _db.SaveChangesAsync(cancellationToken);
        }

        var job = await EnqueueSyncAsync(teacherId, account.Id, TriggerTypes.FileImport, cancellationToken);
        await _sync.ProcessJobAsync(job.Id, stream, fileName, cancellationToken);
        var mapped = await MapJobAsync(job.Id, cancellationToken);
        return (200, new ImportFileResultDto
        {
            SyncJobId = job.Id,
            ReceivedCount = mapped?.History?.ReceivedCount ?? 0,
            Message = mapped?.Status == SyncJobStatuses.Failed
                ? mapped.ErrorMessage ?? "Ошибка импорта"
                : "Файл обработан."
        }, null, null);
    }

    public async Task<List<DeliveryBatchDto>> GetDeliveriesAsync(string teacherId, CancellationToken cancellationToken)
    {
        var jobIds = await _db.SyncJobs.AsNoTracking()
            .Where(x => x.TeacherId == teacherId)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);
        return await _db.DeliveryBatches.AsNoTracking()
            .Where(x => jobIds.Contains(x.SyncJobId))
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => new DeliveryBatchDto
            {
                Id = x.Id,
                SyncJobId = x.SyncJobId,
                ExternalBatchId = x.ExternalBatchId,
                DeliveryStatus = x.DeliveryStatus,
                AttemptCount = x.AttemptCount,
                CreatedAt = x.CreatedAt,
                DeliveredAt = x.DeliveredAt,
                LastError = x.LastError
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<(int Status, DeliveryBatchDto? Batch, string? Title, string? Detail)> RetryDeliveryAsync(
        string teacherId,
        Guid id,
        CancellationToken cancellationToken)
    {
        var batch = await _db.DeliveryBatches
            .Include(x => x.SyncJob)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (batch?.SyncJob is null || batch.SyncJob.TeacherId != teacherId)
        {
            return (404, null, "Не найдено", "Пакет доставки не найден.");
        }

        await _sync.DeliverBatchAsync(batch, cancellationToken);
        return (200, new DeliveryBatchDto
        {
            Id = batch.Id,
            SyncJobId = batch.SyncJobId,
            ExternalBatchId = batch.ExternalBatchId,
            DeliveryStatus = batch.DeliveryStatus,
            AttemptCount = batch.AttemptCount,
            CreatedAt = batch.CreatedAt,
            DeliveredAt = batch.DeliveredAt,
            LastError = batch.LastError
        }, null, null);
    }

    private async Task DisconnectInternalAsync(ExternalAccount account, CancellationToken cancellationToken)
    {
        account.IsActive = false;
        account.ConnectionStatus = ConnectionStatuses.Disconnected;
        account.EncryptedCredentials = null;
        account.LastError = null;
        foreach (var session in await _db.AuthSessions.Where(x => x.ExternalAccountId == account.Id).ToListAsync(cancellationToken))
        {
            session.IsRevoked = true;
            session.EncryptedSessionData = _protector.ProtectBytes([]);
        }

        var queued = await _db.SyncJobs
            .Where(x => x.ExternalAccountId == account.Id && (x.Status == SyncJobStatuses.Queued || x.Status == SyncJobStatuses.Running))
            .ToListAsync(cancellationToken);
        foreach (var job in queued)
        {
            job.Status = SyncJobStatuses.Cancelled;
            job.CompletedAt = DateTime.UtcNow;
            job.ErrorMessage = "Аккаунт отключён.";
        }

        var settings = await _db.SyncSettings.FirstOrDefaultAsync(x => x.TeacherId == account.TeacherId, cancellationToken);
        if (settings is not null)
        {
            settings.AutoSyncEnabled = false;
            settings.NextSyncAt = null;
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task<SyncJob> EnqueueSyncAsync(string teacherId, Guid accountId, string triggerType, CancellationToken cancellationToken)
    {
        var job = new SyncJob
        {
            Id = Guid.NewGuid(),
            TeacherId = teacherId,
            ExternalAccountId = accountId,
            TriggerType = triggerType,
            Status = SyncJobStatuses.Queued,
            CreatedAt = DateTime.UtcNow
        };
        _db.SyncJobs.Add(job);
        await _db.SaveChangesAsync(cancellationToken);
        return job;
    }

    private async Task<SyncSetting> EnsureSettingsAsync(string teacherId, CancellationToken cancellationToken)
    {
        var settings = await _db.SyncSettings.FirstOrDefaultAsync(x => x.TeacherId == teacherId, cancellationToken);
        if (settings is not null)
        {
            return settings;
        }

        settings = new SyncSetting
        {
            Id = Guid.NewGuid(),
            TeacherId = teacherId,
            AutoSyncEnabled = false,
            SyncInterval = SyncIntervals.Manual
        };
        _db.SyncSettings.Add(settings);
        await _db.SaveChangesAsync(cancellationToken);
        return settings;
    }

    private IQueryable<ExternalAccount> ActiveAccountQuery(string teacherId)
        => _db.ExternalAccounts.Where(x => x.TeacherId == teacherId && x.IsActive);

    private async Task<SyncJobDto?> MapJobAsync(Guid id, CancellationToken cancellationToken)
    {
        var job = await _db.SyncJobs.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (job is null)
        {
            return null;
        }

        var history = await _db.SyncHistories.AsNoTracking().FirstOrDefaultAsync(x => x.SyncJobId == id, cancellationToken);
        return new SyncJobDto
        {
            Id = job.Id,
            TriggerType = job.TriggerType,
            Status = job.Status,
            CurrentStage = job.CurrentStage,
            ErrorMessage = job.ErrorMessage,
            CreatedAt = job.CreatedAt,
            StartedAt = job.StartedAt,
            CompletedAt = job.CompletedAt,
            History = history is null ? null : new SyncHistoryDto
            {
                Id = history.Id,
                SyncJobId = history.SyncJobId,
                StartedAt = history.StartedAt,
                CompletedAt = history.CompletedAt,
                ReceivedCount = history.ReceivedCount,
                NewCount = history.NewCount,
                ChangedCount = history.ChangedCount,
                UnchangedCount = history.UnchangedCount,
                ErrorCount = history.ErrorCount,
                ResultStatus = history.ResultStatus,
                TriggerType = job.TriggerType
            }
        };
    }

    private static AuthorDto MapAuthor(AuthorProfile profile) => new()
    {
        AuthorId = profile.AuthorId,
        SpinCode = profile.SpinCode,
        Orcid = profile.Orcid,
        FullName = profile.FullName,
        Organization = profile.Organization,
        ProfileUrl = profile.ProfileUrl,
        UpdatedAt = profile.UpdatedAt
    };

    private static SyncSettingsDto MapSettings(SyncSetting settings) => new()
    {
        AutoSyncEnabled = settings.AutoSyncEnabled,
        SyncInterval = settings.SyncInterval,
        NextSyncAt = settings.NextSyncAt,
        LastSyncAt = settings.LastSyncAt
    };
}
