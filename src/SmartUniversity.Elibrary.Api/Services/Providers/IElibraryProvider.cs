using System.Text.Json.Serialization;

namespace SmartUniversity.Elibrary.Api.Services.Providers;

public interface IElibraryProvider
{
    string ProviderType { get; }

    Task<ProviderAuthResult> AuthenticateAsync(ProviderCredentials credentials, CancellationToken cancellationToken);

    Task<ProviderAuthorProfile?> GetAuthorProfileAsync(ProviderSession session, CancellationToken cancellationToken);

    Task<IReadOnlyList<ProviderPublication>> GetPublicationsAsync(ProviderSession session, CancellationToken cancellationToken);

    Task<IReadOnlyList<ProviderMetric>> GetMetricsAsync(ProviderSession session, CancellationToken cancellationToken);

    Task<ProviderAuthResult> CheckSessionAsync(ProviderSession session, CancellationToken cancellationToken);
}

public sealed class ProviderCredentials
{
    public string Login { get; init; } = "";
    public string? Password { get; init; }
    public Stream? ImportStream { get; init; }
    public string? ImportFileName { get; init; }
    public byte[]? ExistingSessionData { get; init; }
}

public sealed class ProviderSession
{
    public string Login { get; init; } = "";
    public string? Password { get; init; }
    public byte[]? SessionData { get; init; }
    public string? AuthorId { get; init; }
    public Stream? ImportStream { get; init; }
    public string? ImportFileName { get; init; }
}

public sealed class ProviderAuthResult
{
    public bool Success { get; init; }
    public string Status { get; init; } = "";
    public string? ErrorMessage { get; init; }
    public byte[]? SessionData { get; init; }
    public DateTime? ExpiresAt { get; init; }
    public ProviderAuthorProfile? Author { get; init; }
}

public sealed class ProviderAuthorProfile
{
    public string? AuthorId { get; init; }
    public string? SpinCode { get; init; }
    public string? Orcid { get; init; }
    public string? FullName { get; init; }
    public string? Organization { get; init; }
    public string? ProfileUrl { get; init; }
}

public sealed class ProviderMetric
{
    public string Name { get; init; } = "";
    public string? Value { get; init; }
    public string Source { get; init; } = "eLibrary";
}

public sealed class ProviderPublication
{
    public string ExternalId { get; set; } = "";
    public string Title { get; set; } = "";
    public string? AlternativeTitle { get; set; }
    public int? Year { get; set; }
    public DateOnly? PublicationDate { get; set; }
    public string? PublicationType { get; set; }
    public string? Journal { get; set; }
    public string? JournalIssn { get; set; }
    public string? Publisher { get; set; }
    public string? City { get; set; }
    public string? Country { get; set; }
    public string? Volume { get; set; }
    public string? Issue { get; set; }
    public string? PagesFrom { get; set; }
    public string? PagesTo { get; set; }
    public int? PageCount { get; set; }
    public string? Doi { get; set; }
    public string? Edn { get; set; }
    public string? Isbn { get; set; }
    public string? Issn { get; set; }
    public string? Language { get; set; }
    public string? Abstract { get; set; }
    public string? Keywords { get; set; }
    public int? CitationCount { get; set; }
    public string? Url { get; set; }
    public List<ProviderAuthor> Authors { get; set; } = [];
    public List<ProviderIndexing> Indexing { get; set; } = [];

    [JsonIgnore]
    public string? RawPayload { get; set; }
}

public sealed class ProviderAuthor
{
    public string FullName { get; set; } = "";
    public int AuthorOrder { get; set; }
    public string? Orcid { get; set; }
    public string? ElibraryAuthorId { get; set; }
    public string? SpinCode { get; set; }
    public string? Affiliation { get; set; }
}

public sealed class ProviderIndexing
{
    public string Type { get; set; } = "";
    public string Status { get; set; } = "Confirmed";
    public string? Source { get; set; }
}
