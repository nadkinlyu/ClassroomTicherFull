using SmartUniversity.Mobile.Core.Navigation;
using SmartUniversity.Mobile.Modules.SchedulePlanning.Services;
using SmartUniversity.Mobile.Modules.SchedulePlanning.ViewModels;

namespace SmartUniversity.Mobile.Modules.SchedulePlanning;

public sealed class SchedulePlanningModule : IAppModule
{
    public void RegisterServices(IServiceCollection services)
    {
        services.AddSingleton<PlanningApiService>();
        services.AddTransient<PlanningHomeViewModel>();
        services.AddTransient<PlanEditViewModel>();
    }

    public void RegisterRoutes()
    {
        Routing.RegisterRoute(SchedulePlanningRoutes.Home, typeof(PlanningHomePage));
        Routing.RegisterRoute(SchedulePlanningRoutes.Edit, typeof(PlanEditPage));
    }
}

internal static class SchedulePlanningRoutes
{
    public const string Home = "schedule-planning";
    public const string Edit = "schedule-planning/edit";
}

internal static class SchedulePlanningPages
{
    public static T Resolve<T>() where T : class
        => IPlatformApplication.Current?.Services.GetService<T>()
           ?? throw new InvalidOperationException($"Сервис {typeof(T).Name} не зарегистрирован.");
}
