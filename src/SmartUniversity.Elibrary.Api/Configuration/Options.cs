using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;

namespace SmartUniversity.Elibrary.Api.Configuration;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "SmartUniversity.Identity";
    public string Audience { get; set; } = "SmartUniversity";
    public string PublicKeyPath { get; set; } = "Keys/jwt-public.pem";
}

public sealed class ElibraryOptions
{
    public const string SectionName = "Elibrary";

    public string DefaultProvider { get; set; } = "Mock";
    public bool AllowLiveBrowser { get; set; }
    public long MaxImportFileBytes { get; set; } = 5 * 1024 * 1024;
    public int MaxConcurrentSyncJobs { get; set; } = 1;
    public int DeliveryMaxAttempts { get; set; } = 5;
    public int WorkerPollSeconds { get; set; } = 15;
}

public sealed class ScienceIntegrationOptions
{
    public const string SectionName = "Science";

    public string BaseUrl { get; set; } = "http://localhost:5083/";
    public string ImportPath { get; set; } = "api/publications/import";
}

public static class JwtKeyProvider
{
    public static RsaSecurityKey CreateValidationKey(JwtOptions options, IHostEnvironment environment)
    {
        var publicPath = ResolvePath(options.PublicKeyPath, environment);
        if (!File.Exists(publicPath))
        {
            throw new InvalidOperationException(
                $"Публичный ключ JWT не найден: {publicPath}. Скопируйте jwt-public.pem из Identity Service.");
        }

        var publicPem = File.ReadAllText(publicPath);
        var key = RSA.Create();
        key.ImportFromPem(publicPem);
        return new RsaSecurityKey(key) { KeyId = "smart-university-identity" };
    }

    public static string ResolvePath(string path, IHostEnvironment environment)
    {
        if (Path.IsPathRooted(path) && File.Exists(path))
        {
            return path;
        }

        var rooted = Path.IsPathRooted(path) ? path : Path.Combine(environment.ContentRootPath, path);
        if (File.Exists(rooted))
        {
            return rooted;
        }

        var beside = Path.Combine(AppContext.BaseDirectory, Path.IsPathRooted(path) ? Path.GetFileName(path) : path);
        return File.Exists(beside) ? beside : rooted;
    }
}
