using SmartUniversity.Elibrary.Api.Configuration;
using SmartUniversity.Elibrary.Api.Models;
using Microsoft.Extensions.Options;

namespace SmartUniversity.Elibrary.Api.Services.Providers;

public interface IElibraryProviderFactory
{
    IElibraryProvider Get(string providerType);
}

public sealed class ElibraryProviderFactory : IElibraryProviderFactory
{
    private readonly IEnumerable<IElibraryProvider> _providers;
    private readonly ElibraryOptions _options;

    public ElibraryProviderFactory(IEnumerable<IElibraryProvider> providers, IOptions<ElibraryOptions> options)
    {
        _providers = providers;
        _options = options.Value;
    }

    public IElibraryProvider Get(string providerType)
    {
        var key = string.IsNullOrWhiteSpace(providerType) ? _options.DefaultProvider : providerType.Trim();
        if (string.Equals(key, ProviderTypes.Browser, StringComparison.OrdinalIgnoreCase) && !_options.AllowLiveBrowser)
        {
            key = ProviderTypes.Mock;
        }

        var provider = _providers.FirstOrDefault(x => string.Equals(x.ProviderType, key, StringComparison.OrdinalIgnoreCase));
        if (provider is null)
        {
            throw new InvalidOperationException($"Поставщик данных '{key}' не зарегистрирован.");
        }

        return provider;
    }
}
