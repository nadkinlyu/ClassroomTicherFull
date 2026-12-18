using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;

namespace SmartUniversity.SchedulePlanning.Api.Configuration;

public static class JwtKeyProvider
{
    public static RsaSecurityKey CreateValidationKey(JwtOptions options, IHostEnvironment environment)
    {
        var publicPath = ResolvePath(options.PublicKeyPath, environment);
        if (!File.Exists(publicPath))
        {
            throw new InvalidOperationException(
                $"Публичный ключ JWT не найден: {publicPath}. Скопируйте jwt-public.pem из Identity Service. Новая пара ключей не создаётся.");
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
