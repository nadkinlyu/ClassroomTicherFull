using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SmartUniversity.Elibrary.Api.DTOs;
using SmartUniversity.Elibrary.Api.Services.Providers;

namespace SmartUniversity.Elibrary.Api.Services.Parsing;

public sealed class PublicationNormalizer
{
    private static readonly JsonSerializerOptions Json = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    public ProviderPublication Normalize(ProviderPublication publication)
    {
        publication.ExternalId = Clean(publication.ExternalId) ?? Guid.NewGuid().ToString("N");
        publication.Title = Clean(publication.Title) ?? "";
        publication.AlternativeTitle = Clean(publication.AlternativeTitle);
        publication.PublicationType = MapType(Clean(publication.PublicationType));
        publication.Journal = Clean(publication.Journal);
        publication.Publisher = Clean(publication.Publisher);
        publication.City = Clean(publication.City);
        publication.Country = Clean(publication.Country);
        publication.Volume = Clean(publication.Volume);
        publication.Issue = Clean(publication.Issue);
        publication.PagesFrom = Clean(publication.PagesFrom);
        publication.PagesTo = Clean(publication.PagesTo);
        publication.Doi = Clean(publication.Doi);
        publication.Edn = Clean(publication.Edn);
        publication.Isbn = Clean(publication.Isbn);
        publication.Issn = Clean(publication.Issn);
        publication.Language = Clean(publication.Language);
        publication.Abstract = Clean(publication.Abstract);
        publication.Keywords = Clean(publication.Keywords);
        publication.Url = Clean(publication.Url);
        publication.Authors = publication.Authors
            .Where(x => !string.IsNullOrWhiteSpace(x.FullName))
            .Select((x, index) => new ProviderAuthor
            {
                FullName = x.FullName.Trim(),
                AuthorOrder = x.AuthorOrder > 0 ? x.AuthorOrder : index + 1,
                Orcid = Clean(x.Orcid),
                ElibraryAuthorId = Clean(x.ElibraryAuthorId),
                SpinCode = Clean(x.SpinCode),
                Affiliation = Clean(x.Affiliation)
            })
            .OrderBy(x => x.AuthorOrder)
            .ToList();
        publication.Indexing = publication.Indexing
            .Where(x => !string.IsNullOrWhiteSpace(x.Type))
            .Select(x => new ProviderIndexing
            {
                Type = x.Type.Trim(),
                Status = string.IsNullOrWhiteSpace(x.Status) ? "Confirmed" : x.Status.Trim(),
                Source = Clean(x.Source)
            })
            .ToList();
        return publication;
    }

    public string ComputeHash(ProviderPublication publication)
    {
        var payload = ToScienceDto(publication);
        var json = JsonSerializer.Serialize(payload, Json);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(json));
        return Convert.ToHexString(bytes);
    }

    public string ToNormalizedJson(ProviderPublication publication)
        => JsonSerializer.Serialize(ToScienceDto(publication), Json);

    public ScienceImportPublicationDto ToScienceDto(ProviderPublication publication) => new()
    {
        ExternalId = publication.ExternalId,
        Title = publication.Title,
        AlternativeTitle = publication.AlternativeTitle,
        Year = publication.Year,
        PublicationDate = publication.PublicationDate,
        PublicationType = publication.PublicationType,
        Journal = publication.Journal,
        JournalIssn = publication.JournalIssn,
        Publisher = publication.Publisher,
        City = publication.City,
        Country = publication.Country,
        Volume = publication.Volume,
        Issue = publication.Issue,
        PagesFrom = publication.PagesFrom,
        PagesTo = publication.PagesTo,
        PageCount = publication.PageCount,
        Doi = publication.Doi,
        Edn = publication.Edn,
        Isbn = publication.Isbn,
        Issn = publication.Issn,
        Language = publication.Language,
        Abstract = publication.Abstract,
        Keywords = publication.Keywords,
        CitationCount = publication.CitationCount,
        Authors = publication.Authors.Select(x => new ScienceImportAuthorDto
        {
            FullName = x.FullName,
            AuthorOrder = x.AuthorOrder,
            Orcid = x.Orcid,
            ElibraryAuthorId = x.ElibraryAuthorId,
            SpinCode = x.SpinCode,
            Affiliation = x.Affiliation
        }).ToList(),
        Indexing = publication.Indexing.Select(x => new ScienceImportIndexingDto
        {
            Type = x.Type,
            Status = x.Status,
            Source = x.Source
        }).ToList(),
        Url = publication.Url
    };

    public ProviderPublication? FromNormalizedJson(string json)
        => JsonSerializer.Deserialize<ProviderPublication>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

    private static string? Clean(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string MapType(string? value) => value?.Trim() switch
    {
        null or "" => "Article",
        "Статья" or "article" or "Article" => "Article",
        "Монография" or "book" or "Monograph" => "Monograph",
        "Учебник" or "Textbook" => "Textbook",
        "Учебное пособие" or "StudyGuide" => "StudyGuide",
        "Конференция" or "Conference" or "proceedings" => "Conference",
        _ => value
    };
}
