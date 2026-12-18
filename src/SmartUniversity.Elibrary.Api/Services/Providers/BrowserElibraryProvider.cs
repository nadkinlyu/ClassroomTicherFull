using SmartUniversity.Elibrary.Api.Configuration;
using SmartUniversity.Elibrary.Api.Models;
using Microsoft.Extensions.Options;

namespace SmartUniversity.Elibrary.Api.Services.Providers;

/// <summary>
/// Scaffolding for permitted Playwright-based access. Live eLIBRARY calls are disabled unless AllowLiveBrowser=true.
/// CAPTCHA and site protections are never bypassed.
/// </summary>
public sealed class BrowserElibraryProvider : IElibraryProvider
{
    private readonly ElibraryOptions _options;

    public BrowserElibraryProvider(IOptions<ElibraryOptions> options) => _options = options.Value;

    public string ProviderType => ProviderTypes.Browser;

    public Task<ProviderAuthResult> AuthenticateAsync(ProviderCredentials credentials, CancellationToken cancellationToken)
        => Task.FromResult(Blocked());

    public Task<ProviderAuthResult> CheckSessionAsync(ProviderSession session, CancellationToken cancellationToken)
        => Task.FromResult(Blocked());

    public Task<ProviderAuthorProfile?> GetAuthorProfileAsync(ProviderSession session, CancellationToken cancellationToken)
        => Task.FromResult<ProviderAuthorProfile?>(null);

    public Task<IReadOnlyList<ProviderPublication>> GetPublicationsAsync(ProviderSession session, CancellationToken cancellationToken)
        => Task.FromException<IReadOnlyList<ProviderPublication>>(new InvalidOperationException(Message()));

    public Task<IReadOnlyList<ProviderMetric>> GetMetricsAsync(ProviderSession session, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<ProviderMetric>>([]);

    private ProviderAuthResult Blocked() => new()
    {
        Success = false,
        Status = ConnectionStatuses.Error,
        ErrorMessage = Message()
    };

    private string Message()
        => _options.AllowLiveBrowser
            ? "Браузерная интеграция включена в конфигурации, но реальное взаимодействие с eLIBRARY не активировано без явного разрешения."
            : "Отсутствует разрешённый доступ к браузерной интеграции eLIBRARY. Используйте Mock или импорт файла.";
}
