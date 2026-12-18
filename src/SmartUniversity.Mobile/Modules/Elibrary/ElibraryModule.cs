using SmartUniversity.Mobile.Core.Navigation;
using SmartUniversity.Mobile.Modules.Elibrary.Services;
using SmartUniversity.Mobile.Modules.Elibrary.ViewModels;

namespace SmartUniversity.Mobile.Modules.Elibrary;

public sealed class ElibraryModule : IAppModule
{
    public void RegisterServices(IServiceCollection services)
    {
        services.AddSingleton<ElibraryApiService>();
        services.AddTransient<ElibraryHubViewModel>();
        services.AddTransient<ElibraryHistoryViewModel>();
        services.AddTransient<ElibrarySettingsViewModel>();
        services.AddTransient<ElibraryImportViewModel>();
    }

    public void RegisterRoutes()
    {
        Routing.RegisterRoute(ElibraryRoutes.Home, typeof(ElibraryHomePage));
        Routing.RegisterRoute(ElibraryRoutes.History, typeof(ElibraryHistoryPage));
        Routing.RegisterRoute(ElibraryRoutes.Settings, typeof(ElibrarySettingsPage));
        Routing.RegisterRoute(ElibraryRoutes.Import, typeof(ElibraryImportPage));
    }
}

internal static class ElibraryRoutes
{
    public const string Home = "elibrary";
    public const string History = "elibrary-history";
    public const string Settings = "elibrary-settings";
    public const string Import = "elibrary-import";
}
