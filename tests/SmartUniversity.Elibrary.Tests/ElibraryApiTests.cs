using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using SmartUniversity.Elibrary.Api.DTOs;
using SmartUniversity.Elibrary.Api.Models;

namespace SmartUniversity.Elibrary.Tests;

public sealed class ElibraryApiTests : IClassFixture<ElibraryApiFactory>
{
    private readonly ElibraryApiFactory _factory;

    public ElibraryApiTests(ElibraryApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Health_IsAnonymous()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Connect_DemoAccount_AndSync()
    {
        var teacher = Guid.NewGuid().ToString("N");
        var client = TestTokens.Client(_factory, teacher);

        var connect = await client.PostAsJsonAsync("/api/elibrary/connect", new ConnectRequest
        {
            Login = "demo",
            Password = "demo",
            ProviderType = ProviderTypes.Mock
        });
        var account = await TestJson.Read<AccountDto>(connect);
        Assert.Equal(ConnectionStatuses.Connected, account.ConnectionStatus);
        Assert.True(account.PublicationCount >= 50);

        var author = await TestJson.Read<AuthorDto>(await client.GetAsync("/api/elibrary/author"));
        Assert.Equal("12345678", author.AuthorId);
        Assert.Equal("1234-5678", author.SpinCode);

        var metrics = await TestJson.Read<List<MetricDto>>(await client.GetAsync("/api/elibrary/metrics"));
        Assert.Contains(metrics, x => x.Name == "HirschIndex");

        var sync = await client.PostAsJsonAsync("/api/elibrary/sync", new SyncRequest { TriggerType = TriggerTypes.Manual });
        Assert.Equal(HttpStatusCode.Accepted, sync.StatusCode);
        var job = await TestJson.Read<SyncJobDto>(sync);
        Assert.Equal(SyncJobStatuses.Completed, job.Status);
        Assert.NotNull(job.History);
        Assert.True(job.History!.UnchangedCount >= 50);
    }

    [Fact]
    public async Task Connect_InvalidCredentials_ReturnsProblem()
    {
        var client = TestTokens.Client(_factory, Guid.NewGuid().ToString("N"));
        var response = await client.PostAsJsonAsync("/api/elibrary/connect", new ConnectRequest
        {
            Login = "demo",
            Password = "wrong",
            ProviderType = ProviderTypes.Mock
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CaptchaLogin_StopsAutomation()
    {
        var client = TestTokens.Client(_factory, Guid.NewGuid().ToString("N"));
        var response = await client.PostAsJsonAsync("/api/elibrary/connect", new ConnectRequest
        {
            Login = "captcha",
            Password = "demo",
            ProviderType = ProviderTypes.Mock
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("CAPTCHA", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ImportJsonFile_Works()
    {
        var client = TestTokens.Client(_factory, Guid.NewGuid().ToString("N"));
        var json = """
        {
          "publications": [
            {
              "externalId": "file-1",
              "title": "Импорт из файла",
              "year": 2024,
              "publicationType": "Article",
              "authors": [
                { "fullName": "Иванов Иван Иванович", "authorOrder": 1 },
                { "fullName": "Петров Пётр Петрович", "authorOrder": 2 }
              ]
            },
            {
              "externalId": "file-2",
              "title": "Без DOI и EDN",
              "year": 2023,
              "publicationType": "Monograph",
              "doi": null,
              "edn": null,
              "authors": [ { "fullName": "Иванов Иван Иванович", "authorOrder": 1 } ]
            }
          ]
        }
        """;
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(Encoding.UTF8.GetBytes(json))
        {
            Headers = { ContentType = new MediaTypeHeaderValue("application/json") }
        }, "file", "pubs.json");

        var response = await client.PostAsync("/api/elibrary/import-file", content);
        var result = await TestJson.Read<ImportFileResultDto>(response);
        Assert.Equal(2, result.ReceivedCount);
    }

    [Fact]
    public async Task ScienceUnavailable_KeepsBatchForRetry()
    {
        _factory.StubScience.FailNext = true;
        var client = TestTokens.Client(_factory, Guid.NewGuid().ToString("N"));
        await client.PostAsJsonAsync("/api/elibrary/connect", new ConnectRequest
        {
            Login = "demo",
            Password = "demo",
            ProviderType = ProviderTypes.Mock
        });

        var deliveries = await TestJson.Read<List<DeliveryBatchDto>>(await client.GetAsync("/api/elibrary/deliveries"));
        Assert.NotEmpty(deliveries);
        var failed = Assert.Single(deliveries);
        Assert.Equal(DeliveryStatuses.Failed, failed.DeliveryStatus);

        var retry = await client.PostAsync($"/api/elibrary/deliveries/{failed.Id}/retry", null);
        var batch = await TestJson.Read<DeliveryBatchDto>(retry);
        Assert.Equal(DeliveryStatuses.Delivered, batch.DeliveryStatus);
    }

    [Fact]
    public async Task Isolation_OtherTeacherCannotSeeAccount()
    {
        var teacherA = Guid.NewGuid().ToString("N");
        var teacherB = Guid.NewGuid().ToString("N");
        var clientA = TestTokens.Client(_factory, teacherA);
        var clientB = TestTokens.Client(_factory, teacherB);

        await clientA.PostAsJsonAsync("/api/elibrary/connect", new ConnectRequest
        {
            Login = "demo",
            Password = "demo",
            ProviderType = ProviderTypes.Mock
        });

        var foreign = await clientB.GetAsync("/api/elibrary/account");
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
    }

    [Fact]
    public async Task Disconnect_RemovesSecrets_AndStopsFutureJobs()
    {
        var teacher = Guid.NewGuid().ToString("N");
        var client = TestTokens.Client(_factory, teacher);
        await client.PostAsJsonAsync("/api/elibrary/connect", new ConnectRequest
        {
            Login = "demo",
            Password = "demo",
            ProviderType = ProviderTypes.Mock
        });

        var disconnect = await client.DeleteAsync("/api/elibrary/account");
        Assert.Equal(HttpStatusCode.NoContent, disconnect.StatusCode);

        var account = await client.GetAsync("/api/elibrary/account");
        Assert.Equal(HttpStatusCode.NotFound, account.StatusCode);

        var sync = await client.PostAsJsonAsync("/api/elibrary/sync", new SyncRequest());
        Assert.Equal(HttpStatusCode.NotFound, sync.StatusCode);
    }

    [Fact]
    public async Task Settings_UpdateInterval()
    {
        var client = TestTokens.Client(_factory, Guid.NewGuid().ToString("N"));
        await client.PostAsJsonAsync("/api/elibrary/connect", new ConnectRequest
        {
            Login = "demo",
            Password = "demo",
            ProviderType = ProviderTypes.Mock
        });

        var updated = await client.PutAsJsonAsync("/api/elibrary/settings", new UpdateSyncSettingsRequest
        {
            AutoSyncEnabled = true,
            SyncInterval = SyncIntervals.Weekly
        });
        var settings = await TestJson.Read<SyncSettingsDto>(updated);
        Assert.True(settings.AutoSyncEnabled);
        Assert.Equal(SyncIntervals.Weekly, settings.SyncInterval);
        Assert.NotNull(settings.NextSyncAt);
    }

    [Fact]
    public async Task Unauthorized_WithoutToken()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync("/api/elibrary/account");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task History_ReturnsRows()
    {
        var client = TestTokens.Client(_factory, Guid.NewGuid().ToString("N"));
        await client.PostAsJsonAsync("/api/elibrary/connect", new ConnectRequest
        {
            Login = "demo",
            Password = "demo",
            ProviderType = ProviderTypes.Mock
        });
        var history = await TestJson.Read<List<SyncHistoryDto>>(await client.GetAsync("/api/elibrary/history"));
        Assert.NotEmpty(history);
    }

    [Fact]
    public async Task Check_ConnectedAccount_Ok()
    {
        var client = TestTokens.Client(_factory, Guid.NewGuid().ToString("N"));
        await client.PostAsJsonAsync("/api/elibrary/connect", new ConnectRequest
        {
            Login = "demo",
            Password = "demo",
            ProviderType = ProviderTypes.Mock
        });
        var check = await TestJson.Read<CheckConnectionDto>(await client.PostAsync("/api/elibrary/check", null));
        Assert.True(check.Ok);
    }
}

public sealed class ProviderUnitTests
{
    [Fact]
    public async Task MockProvider_LoadsAtLeastFiftyPublications()
    {
        var env = new FakeHostEnvironment();
        var provider = new SmartUniversity.Elibrary.Api.Services.Providers.MockElibraryProvider(
            env,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<SmartUniversity.Elibrary.Api.Services.Providers.MockElibraryProvider>.Instance);
        var auth = await provider.AuthenticateAsync(new SmartUniversity.Elibrary.Api.Services.Providers.ProviderCredentials
        {
            Login = "demo",
            Password = "demo"
        }, CancellationToken.None);
        Assert.True(auth.Success);
        var pubs = await provider.GetPublicationsAsync(new SmartUniversity.Elibrary.Api.Services.Providers.ProviderSession
        {
            Login = "demo",
            SessionData = auth.SessionData
        }, CancellationToken.None);
        Assert.True(pubs.Count >= 50);
    }

    [Fact]
    public async Task FileImport_ParsesXml()
    {
        var normalizer = new SmartUniversity.Elibrary.Api.Services.Parsing.PublicationNormalizer();
        var provider = new SmartUniversity.Elibrary.Api.Services.Providers.FileImportProvider(normalizer);
        var xml = """
        <publications>
          <publication>
            <externalId>x1</externalId>
            <title>XML title</title>
            <year>2020</year>
            <author><fullName>Author One</fullName></author>
          </publication>
        </publications>
        """;
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        var pubs = await provider.GetPublicationsAsync(new SmartUniversity.Elibrary.Api.Services.Providers.ProviderSession
        {
            Login = "file",
            ImportStream = stream,
            ImportFileName = "a.xml"
        }, CancellationToken.None);
        Assert.Single(pubs);
        Assert.Equal("XML title", pubs[0].Title);
    }

    private sealed class FakeHostEnvironment : Microsoft.Extensions.Hosting.IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = FindRepoRoot();
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; }
            = new Microsoft.Extensions.FileProviders.NullFileProvider();

        private static string FindRepoRoot()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null)
            {
                if (File.Exists(Path.Combine(directory.FullName, "SmartUniversity.sln")))
                {
                    return directory.FullName;
                }

                directory = directory.Parent;
            }

            return AppContext.BaseDirectory;
        }
    }
}
