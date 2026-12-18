using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using SmartUniversity.Elibrary.Api.Data;
using SmartUniversity.Elibrary.Api.Services.Integration;

namespace SmartUniversity.Elibrary.Tests;

public sealed class ElibraryApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = "ElibraryTests_" + Guid.NewGuid().ToString("N");
    public StubScienceDeliveryClient StubScience { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<ElibraryDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<ElibraryDbContext>>();
            services.RemoveAll<ElibraryDbContext>();
            services.AddDbContext<ElibraryDbContext>(options => options.UseInMemoryDatabase(_databaseName));

            services.RemoveAll<IScienceDeliveryClient>();
            services.AddSingleton<IScienceDeliveryClient>(StubScience);

            services.RemoveAll<IHostedService>();
        });
    }
}
