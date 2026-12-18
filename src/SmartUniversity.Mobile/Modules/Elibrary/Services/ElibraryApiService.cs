using SmartUniversity.Mobile.Core.Configuration;
using SmartUniversity.Mobile.Core.Networking;
using SmartUniversity.Mobile.Modules.Elibrary.Models;

namespace SmartUniversity.Mobile.Modules.Elibrary.Services;

public sealed class ElibraryApiService
{
    private readonly IApiClient _api;

    public ElibraryApiService(IApiClient api) => _api = api;

    public Task<ElibraryAccount?> ConnectAsync(ElibraryConnectBody body, CancellationToken cancellationToken = default)
        => _api.PostAsync<ElibraryConnectBody, ElibraryAccount>(ServiceNames.Elibrary, "api/elibrary/connect", body, cancellationToken);

    public Task<ElibraryAccount?> GetAccountAsync(CancellationToken cancellationToken = default)
        => _api.GetAsync<ElibraryAccount>(ServiceNames.Elibrary, "api/elibrary/account", cancellationToken);

    public Task DisconnectAsync(CancellationToken cancellationToken = default)
        => _api.DeleteAsync(ServiceNames.Elibrary, "api/elibrary/account", cancellationToken);

    public Task<ElibraryCheck?> CheckAsync(CancellationToken cancellationToken = default)
        => _api.PostAsync<object, ElibraryCheck>(ServiceNames.Elibrary, "api/elibrary/check", new { }, cancellationToken);

    public Task<ElibraryAuthor?> GetAuthorAsync(CancellationToken cancellationToken = default)
        => _api.GetAsync<ElibraryAuthor>(ServiceNames.Elibrary, "api/elibrary/author", cancellationToken);

    public Task<List<ElibraryMetric>?> GetMetricsAsync(CancellationToken cancellationToken = default)
        => _api.GetAsync<List<ElibraryMetric>>(ServiceNames.Elibrary, "api/elibrary/metrics", cancellationToken);

    public Task<ElibrarySyncJob?> SyncAsync(CancellationToken cancellationToken = default)
        => _api.PostAsync<object, ElibrarySyncJob>(ServiceNames.Elibrary, "api/elibrary/sync", new { triggerType = "Manual" }, cancellationToken);

    public Task<ElibrarySyncJob?> GetSyncAsync(Guid id, CancellationToken cancellationToken = default)
        => _api.GetAsync<ElibrarySyncJob>(ServiceNames.Elibrary, "api/elibrary/sync/" + id.ToString("D"), cancellationToken);

    public Task<List<ElibraryHistory>?> GetHistoryAsync(CancellationToken cancellationToken = default)
        => _api.GetAsync<List<ElibraryHistory>>(ServiceNames.Elibrary, "api/elibrary/history", cancellationToken);

    public Task<ElibrarySettings?> GetSettingsAsync(CancellationToken cancellationToken = default)
        => _api.GetAsync<ElibrarySettings>(ServiceNames.Elibrary, "api/elibrary/settings", cancellationToken);

    public Task<ElibrarySettings?> UpdateSettingsAsync(ElibrarySettingsBody body, CancellationToken cancellationToken = default)
        => _api.PutAsync<ElibrarySettingsBody, ElibrarySettings>(ServiceNames.Elibrary, "api/elibrary/settings", body, cancellationToken);

    public Task<ElibraryImportResult?> ImportFileAsync(MultipartFormDataContent content, CancellationToken cancellationToken = default)
        => _api.PostMultipartAsync<ElibraryImportResult>(ServiceNames.Elibrary, "api/elibrary/import-file", content, cancellationToken);
}
