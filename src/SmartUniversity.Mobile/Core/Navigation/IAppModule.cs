namespace SmartUniversity.Mobile.Core.Navigation;

public interface IAppModule
{
    void RegisterServices(IServiceCollection services);
    void RegisterRoutes();
}

public static class ModuleCatalog
{
    public static IReadOnlyList<IAppModule> CreateDefaultModules() =>
    [
        new Modules.Identity.IdentityModule(),
        new Modules.Schedule.ScheduleModule(),
        new Modules.DocumentImport.DocumentImportModule(),
        new Modules.Elibrary.ElibraryModule(),
        new Modules.Science.ScienceModule(),
        new Modules.SchedulePlanning.SchedulePlanningModule()
    ];
}
