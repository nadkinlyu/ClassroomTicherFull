using SmartUniversity.Elibrary.Api.Models;

namespace SmartUniversity.Elibrary.Api.Services.Providers;

/// <summary>
/// Placeholder for an official eLIBRARY API when access is granted.
/// </summary>
public sealed class ApiElibraryProvider : IElibraryProvider
{
    public string ProviderType => ProviderTypes.Api;

    public Task<ProviderAuthResult> AuthenticateAsync(ProviderCredentials credentials, CancellationToken cancellationToken)
        => Task.FromResult(new ProviderAuthResult
        {
            Success = false,
            Status = ConnectionStatuses.Error,
            ErrorMessage = "Официальный API eLIBRARY недоступен в текущей конфигурации."
        });

    public Task<ProviderAuthResult> CheckSessionAsync(ProviderSession session, CancellationToken cancellationToken)
        => AuthenticateAsync(new ProviderCredentials { Login = session.Login }, cancellationToken);

    public Task<ProviderAuthorProfile?> GetAuthorProfileAsync(ProviderSession session, CancellationToken cancellationToken)
        => Task.FromResult<ProviderAuthorProfile?>(null);

    public Task<IReadOnlyList<ProviderPublication>> GetPublicationsAsync(ProviderSession session, CancellationToken cancellationToken)
        => Task.FromException<IReadOnlyList<ProviderPublication>>(
            new InvalidOperationException("Официальный API eLIBRARY недоступен в текущей конфигурации."));

    public Task<IReadOnlyList<ProviderMetric>> GetMetricsAsync(ProviderSession session, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<ProviderMetric>>([]);
}
