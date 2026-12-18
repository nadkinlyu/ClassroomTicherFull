using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.IdentityModel.Tokens;

namespace SmartUniversity.SchedulePlanning.Tests;

internal static class TestTokens
{
    private static readonly object Gate = new();
    private static RSA? _key;

    public static HttpClient Client(PlanningApiFactory factory, string? userId, string role = "Teacher")
    {
        var client = factory.CreateClient();
        if (userId is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Create(userId, role));
        }

        return client;
    }

    public static string Create(string userId, string role = "Teacher")
    {
        lock (Gate)
        {
            _key ??= LoadKey();
            var credentials = new SigningCredentials(new RsaSecurityKey(_key) { KeyId = "smart-university-identity" }, SecurityAlgorithms.RsaSha256);
            var token = new JwtSecurityToken(
                issuer: "SmartUniversity.Identity",
                audience: "SmartUniversity",
                claims:
                [
                    new Claim(JwtRegisteredClaimNames.Sub, userId),
                    new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
                    new Claim(ClaimTypes.NameIdentifier, userId),
                    new Claim(ClaimTypes.Role, role),
                    new Claim("role", role)
                ],
                notBefore: DateTime.UtcNow.AddMinutes(-1),
                expires: DateTime.UtcNow.AddHours(1),
                signingCredentials: credentials);
            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }

    public static string FindIdentityPem(string fileName)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "src", "SmartUniversity.Identity.Api", "Keys", fileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Не найден ключ Identity: " + fileName);
    }

    private static RSA LoadKey()
    {
        var rsa = RSA.Create();
        rsa.ImportFromPem(File.ReadAllText(FindIdentityPem("jwt-private.pem")));
        return rsa;
    }
}

internal static class TestJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web);

    public static async Task<T> Read<T>(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, body);
        var value = JsonSerializer.Deserialize<T>(body, Options);
        Assert.NotNull(value);
        return value!;
    }
}
