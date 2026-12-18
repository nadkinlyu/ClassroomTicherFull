using System.Text.Json;
using SmartUniversity.Elibrary.Api.Models;

namespace SmartUniversity.Elibrary.Api.Services.Providers;

public sealed class MockElibraryProvider : IElibraryProvider
{
    public const string DemoLogin = "demo";
    public const string DemoPassword = "demo";
    public const string CaptchaLogin = "captcha";
    public const string ExpiredLogin = "expired";

    private readonly IHostEnvironment _environment;
    private readonly ILogger<MockElibraryProvider> _logger;
    private IReadOnlyList<ProviderPublication>? _cache;

    public MockElibraryProvider(IHostEnvironment environment, ILogger<MockElibraryProvider> logger)
    {
        _environment = environment;
        _logger = logger;
    }

    public string ProviderType => ProviderTypes.Mock;

    public Task<ProviderAuthResult> AuthenticateAsync(ProviderCredentials credentials, CancellationToken cancellationToken)
    {
        if (string.Equals(credentials.Login, CaptchaLogin, StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(new ProviderAuthResult
            {
                Success = false,
                Status = ConnectionStatuses.CaptchaRequired,
                ErrorMessage = "Требуется CAPTCHA или дополнительная проверка. Автоматическая синхронизация остановлена."
            });
        }

        if (string.Equals(credentials.Login, ExpiredLogin, StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(new ProviderAuthResult
            {
                Success = false,
                Status = ConnectionStatuses.AuthExpired,
                ErrorMessage = "Сессия eLIBRARY истекла. Требуется повторное подключение."
            });
        }

        if (!string.Equals(credentials.Login, DemoLogin, StringComparison.OrdinalIgnoreCase)
            || (!string.IsNullOrEmpty(credentials.Password) && !string.Equals(credentials.Password, DemoPassword, StringComparison.Ordinal)))
        {
            return Task.FromResult(new ProviderAuthResult
            {
                Success = false,
                Status = ConnectionStatuses.Error,
                ErrorMessage = "Неверный логин или пароль eLIBRARY."
            });
        }

        var author = DemoAuthor();
        return Task.FromResult(new ProviderAuthResult
        {
            Success = true,
            Status = ConnectionStatuses.Connected,
            SessionData = System.Text.Encoding.UTF8.GetBytes($"mock-session:{credentials.Login}:{DateTime.UtcNow:O}"),
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            Author = author
        });
    }

    public Task<ProviderAuthResult> CheckSessionAsync(ProviderSession session, CancellationToken cancellationToken)
    {
        if (string.Equals(session.Login, CaptchaLogin, StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(new ProviderAuthResult
            {
                Success = false,
                Status = ConnectionStatuses.CaptchaRequired,
                ErrorMessage = "Требуется CAPTCHA или дополнительная проверка."
            });
        }

        if (string.Equals(session.Login, ExpiredLogin, StringComparison.OrdinalIgnoreCase)
            || session.SessionData is null || session.SessionData.Length == 0)
        {
            return Task.FromResult(new ProviderAuthResult
            {
                Success = false,
                Status = ConnectionStatuses.AuthExpired,
                ErrorMessage = "Сессия eLIBRARY истекла. Требуется повторное подключение."
            });
        }

        return Task.FromResult(new ProviderAuthResult
        {
            Success = true,
            Status = ConnectionStatuses.Connected,
            SessionData = session.SessionData,
            Author = DemoAuthor()
        });
    }

    public Task<ProviderAuthorProfile?> GetAuthorProfileAsync(ProviderSession session, CancellationToken cancellationToken)
        => Task.FromResult<ProviderAuthorProfile?>(DemoAuthor());

    public Task<IReadOnlyList<ProviderPublication>> GetPublicationsAsync(ProviderSession session, CancellationToken cancellationToken)
        => Task.FromResult(LoadPublications());

    public Task<IReadOnlyList<ProviderMetric>> GetMetricsAsync(ProviderSession session, CancellationToken cancellationToken)
    {
        var publications = LoadPublications();
        IReadOnlyList<ProviderMetric> metrics =
        [
            new() { Name = "PublicationCount", Value = publications.Count.ToString(), Source = "Mock" },
            new() { Name = "RincPublicationCount", Value = publications.Count(x => x.Indexing.Any(i => i.Type == "RINC")).ToString(), Source = "Mock" },
            new() { Name = "CitationCount", Value = publications.Sum(x => x.CitationCount ?? 0).ToString(), Source = "Mock" },
            new() { Name = "HirschIndex", Value = "7", Source = "Mock" }
        ];
        return Task.FromResult(metrics);
    }

    private static ProviderAuthorProfile DemoAuthor() => new()
    {
        AuthorId = "12345678",
        SpinCode = "1234-5678",
        Orcid = "0000-0002-1825-0097",
        FullName = "Иванов Иван Иванович",
        Organization = "Приднестровский государственный университет",
        ProfileUrl = "https://elibrary.ru/author_profile.asp?id=12345678"
    };

    private IReadOnlyList<ProviderPublication> LoadPublications()
    {
        if (_cache is not null)
        {
            return _cache;
        }

        foreach (var path in CandidatePaths())
        {
            if (!File.Exists(path))
            {
                continue;
            }

            try
            {
                var json = File.ReadAllText(path);
                var items = JsonSerializer.Deserialize<List<ProviderPublication>>(json, JsonOptions());
                if (items is { Count: > 0 })
                {
                    _cache = items;
                    return _cache;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Не удалось прочитать демонстрационный набор {Path}", path);
            }
        }

        _cache = BuildFallbackDataset();
        return _cache;
    }

    private IEnumerable<string> CandidatePaths()
    {
        yield return Path.Combine(_environment.ContentRootPath, "Samples", "publications.json");
        yield return Path.Combine(AppContext.BaseDirectory, "Samples", "publications.json");
        yield return Path.Combine(_environment.ContentRootPath, "samples", "elibrary", "publications.json");
        yield return Path.Combine(_environment.ContentRootPath, "samples", "publications.json");
        yield return Path.Combine(_environment.ContentRootPath, "..", "..", "..", "samples", "elibrary", "publications.json");
        yield return Path.Combine(_environment.ContentRootPath, "..", "..", "..", "samples", "publications.json");
    }

    private static JsonSerializerOptions JsonOptions() => new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static IReadOnlyList<ProviderPublication> BuildFallbackDataset()
    {
        var types = new[] { "Article", "Monograph", "Textbook", "StudyGuide", "Conference", "Article", "Conference", "Article" };
        var list = new List<ProviderPublication>(55);
        for (var i = 1; i <= 55; i++)
        {
            list.Add(new ProviderPublication
            {
                ExternalId = $"mock-{i:D4}",
                Title = $"Демонстрационная публикация {i}",
                Year = 2000 + (i % 25),
                PublicationType = types[i % types.Length],
                Journal = i % 3 == 0 ? null : $"Журнал {i % 7 + 1}",
                Volume = i % 4 == 0 ? null : (i % 12 + 1).ToString(),
                Issue = i % 5 == 0 ? null : (i % 6 + 1).ToString(),
                PagesFrom = (i * 3).ToString(),
                PagesTo = (i * 3 + 8).ToString(),
                Doi = i % 4 == 0 ? null : $"10.1000/mock.{i}",
                Edn = i % 5 == 0 ? null : $"EDN{i:D5}",
                Language = i % 7 == 0 ? "en" : "ru",
                CitationCount = i % 3 == 0 ? null : i % 17,
                Authors =
                [
                    new ProviderAuthor { FullName = "Иванов Иван Иванович", AuthorOrder = 1, ElibraryAuthorId = "12345678", SpinCode = "1234-5678" },
                    new ProviderAuthor { FullName = "Петров Пётр Петрович", AuthorOrder = 2 }
                ],
                Indexing = i % 2 == 0
                    ? [new ProviderIndexing { Type = "RINC", Status = "Confirmed", Source = "Mock" }]
                    : []
            });
        }

        return list;
    }
}
