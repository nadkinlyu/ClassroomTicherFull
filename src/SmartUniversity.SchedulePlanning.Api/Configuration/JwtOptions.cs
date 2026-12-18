namespace SmartUniversity.SchedulePlanning.Api.Configuration;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "SmartUniversity.Identity";
    public string Audience { get; set; } = "SmartUniversity";
    public string PublicKeyPath { get; set; } = "Keys/jwt-public.pem";
}
