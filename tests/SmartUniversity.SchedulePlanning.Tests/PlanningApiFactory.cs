using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SmartUniversity.SchedulePlanning.Api.Data;

namespace SmartUniversity.SchedulePlanning.Tests;

public sealed class PlanningApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = "PlanningTests_" + Guid.NewGuid().ToString("N");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:PublicKeyPath"] = TestTokens.FindIdentityPem("jwt-public.pem")
            });
        });
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<PlanningDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<PlanningDbContext>>();
            services.RemoveAll<PlanningDbContext>();
            services.AddDbContext<PlanningDbContext>(options => options.UseInMemoryDatabase(_databaseName));
        });
    }
}
