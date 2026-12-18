using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SmartUniversity.SchedulePlanning.Api.Data;

public sealed class PlanningDbContextFactory : IDesignTimeDbContextFactory<PlanningDbContext>
{
    public PlanningDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddUserSecrets(typeof(PlanningDbContextFactory).Assembly, optional: true)
            .AddEnvironmentVariables()
            .Build();

        var connectionString = configuration.GetConnectionString("SchedulePlanningDatabase")
            ?? throw new InvalidOperationException("Не задана строка подключения ConnectionStrings:SchedulePlanningDatabase.");

        var options = new DbContextOptionsBuilder<PlanningDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new PlanningDbContext(options);
    }
}
