using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using SmartUniversity.Elibrary.Api.Models;
using SmartUniversity.Elibrary.Api.Services.Parsing;

namespace SmartUniversity.Elibrary.Api.Services.Providers;

public sealed class FileImportProvider : IElibraryProvider
{
    private readonly PublicationNormalizer _normalizer;

    public FileImportProvider(PublicationNormalizer normalizer) => _normalizer = normalizer;

    public string ProviderType => ProviderTypes.File;

    public Task<ProviderAuthResult> AuthenticateAsync(ProviderCredentials credentials, CancellationToken cancellationToken)
    {
        if (credentials.ImportStream is null)
        {
            return Task.FromResult(new ProviderAuthResult
            {
                Success = false,
                Status = ConnectionStatuses.Error,
                ErrorMessage = "Не передан файл штатной выгрузки."
            });
        }

        return Task.FromResult(new ProviderAuthResult
        {
            Success = true,
            Status = ConnectionStatuses.Connected,
            SessionData = Encoding.UTF8.GetBytes("file-import"),
            Author = new ProviderAuthorProfile
            {
                AuthorId = "file-import",
                FullName = credentials.Login,
                Organization = "Импорт из файла"
            }
        });
    }

    public Task<ProviderAuthResult> CheckSessionAsync(ProviderSession session, CancellationToken cancellationToken)
        => Task.FromResult(new ProviderAuthResult
        {
            Success = session.ImportStream is not null || session.SessionData is not null,
            Status = ConnectionStatuses.Connected
        });

    public Task<ProviderAuthorProfile?> GetAuthorProfileAsync(ProviderSession session, CancellationToken cancellationToken)
        => Task.FromResult<ProviderAuthorProfile?>(new ProviderAuthorProfile
        {
            AuthorId = "file-import",
            FullName = session.Login,
            Organization = "Импорт из файла"
        });

    public async Task<IReadOnlyList<ProviderPublication>> GetPublicationsAsync(ProviderSession session, CancellationToken cancellationToken)
    {
        if (session.ImportStream is null)
        {
            throw new InvalidOperationException("Повреждённая выгрузка: поток файла отсутствует.");
        }

        await using var buffer = new MemoryStream();
        await session.ImportStream.CopyToAsync(buffer, cancellationToken);
        buffer.Position = 0;
        var fileName = session.ImportFileName ?? "import.json";
        var extension = Path.GetExtension(fileName).ToLowerInvariant();

        try
        {
            return extension switch
            {
                ".json" => await ParseJsonAsync(buffer, cancellationToken),
                ".xml" => ParseXml(buffer),
                ".ris" => ParseRis(buffer),
                ".bib" or ".bibtex" => ParseBibTeX(buffer),
                _ => throw new InvalidOperationException("Неподдерживаемый формат выгрузки. Допустимы JSON, XML, RIS, BibTeX.")
            };
        }
        catch (InvalidOperationException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException("Повреждённая выгрузка научных публикаций.", ex);
        }
    }

    public Task<IReadOnlyList<ProviderMetric>> GetMetricsAsync(ProviderSession session, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<ProviderMetric>>([]);

    private async Task<IReadOnlyList<ProviderPublication>> ParseJsonAsync(Stream stream, CancellationToken cancellationToken)
    {
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        var root = document.RootElement;
        JsonElement array = root.ValueKind == JsonValueKind.Array
            ? root
            : root.TryGetProperty("publications", out var publications) ? publications : default;

        if (array.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException("JSON-выгрузка должна содержать массив publications.");
        }

        var list = new List<ProviderPublication>();
        var index = 0;
        foreach (var item in array.EnumerateArray())
        {
            index++;
            var publication = JsonSerializer.Deserialize<ProviderPublication>(item.GetRawText(), new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            }) ?? new ProviderPublication();

            if (string.IsNullOrWhiteSpace(publication.ExternalId))
            {
                publication.ExternalId = publication.Edn
                    ?? publication.Doi
                    ?? $"file-{index:D4}";
            }

            publication.RawPayload = item.GetRawText();
            list.Add(_normalizer.Normalize(publication));
        }

        return list;
    }

    private IReadOnlyList<ProviderPublication> ParseXml(Stream stream)
    {
        var document = XDocument.Load(stream);
        var nodes = document.Descendants().Where(x =>
            x.Name.LocalName.Equals("publication", StringComparison.OrdinalIgnoreCase)
            || x.Name.LocalName.Equals("item", StringComparison.OrdinalIgnoreCase)
            || x.Name.LocalName.Equals("record", StringComparison.OrdinalIgnoreCase)).ToList();

        if (nodes.Count == 0)
        {
            throw new InvalidOperationException("В XML-выгрузке не найдены записи публикаций.");
        }

        var list = new List<ProviderPublication>();
        var index = 0;
        foreach (var node in nodes)
        {
            index++;
            var publication = new ProviderPublication
            {
                ExternalId = Value(node, "externalId", "id", "edn") ?? $"xml-{index:D4}",
                Title = Value(node, "title", "name") ?? $"Без названия {index}",
                Year = int.TryParse(Value(node, "year", "publicationYear"), out var year) ? year : null,
                PublicationType = Value(node, "publicationType", "type") ?? "Article",
                Journal = Value(node, "journal", "source"),
                Doi = Value(node, "doi"),
                Edn = Value(node, "edn"),
                Language = Value(node, "language") ?? "ru",
                CitationCount = int.TryParse(Value(node, "citationCount", "citations"), out var cites) ? cites : null,
                Authors = node.Descendants().Where(x => x.Name.LocalName.Equals("author", StringComparison.OrdinalIgnoreCase))
                    .Select((author, order) => new ProviderAuthor
                    {
                        FullName = Value(author, "fullName", "name") ?? author.Value.Trim(),
                        AuthorOrder = order + 1
                    }).Where(x => !string.IsNullOrWhiteSpace(x.FullName)).ToList(),
                RawPayload = node.ToString(SaveOptions.DisableFormatting)
            };
            list.Add(_normalizer.Normalize(publication));
        }

        return list;
    }

    private IReadOnlyList<ProviderPublication> ParseRis(Stream stream)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var text = reader.ReadToEnd();
        var blocks = text.Split(new[] { "\r\nER  -", "\nER  -", "\rER  -" }, StringSplitOptions.RemoveEmptyEntries);
        var list = new List<ProviderPublication>();
        var index = 0;
        foreach (var block in blocks)
        {
            index++;
            var lines = block.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
            string? Get(string tag) => lines.FirstOrDefault(x => x.StartsWith(tag + "  -", StringComparison.OrdinalIgnoreCase))?[(tag.Length + 3)..].Trim();
            var authors = lines.Where(x => x.StartsWith("AU  -", StringComparison.OrdinalIgnoreCase) || x.StartsWith("A1  -", StringComparison.OrdinalIgnoreCase))
                .Select((line, order) => new ProviderAuthor { FullName = line[5..].Trim(), AuthorOrder = order + 1 })
                .Where(x => !string.IsNullOrWhiteSpace(x.FullName))
                .ToList();
            var yearText = Get("PY") ?? Get("Y1");
            int? year = null;
            if (!string.IsNullOrWhiteSpace(yearText) && yearText.Length >= 4 && int.TryParse(yearText[..4], out var parsed))
            {
                year = parsed;
            }

            var publication = new ProviderPublication
            {
                ExternalId = Get("ID") ?? Get("DO") ?? $"ris-{index:D4}",
                Title = Get("TI") ?? Get("T1") ?? $"RIS запись {index}",
                Year = year,
                PublicationType = MapRisType(Get("TY")),
                Journal = Get("JO") ?? Get("T2"),
                Volume = Get("VL"),
                Issue = Get("IS"),
                PagesFrom = Get("SP"),
                PagesTo = Get("EP"),
                Doi = Get("DO"),
                Language = Get("LA") ?? "ru",
                Abstract = Get("AB"),
                Keywords = string.Join("; ", lines.Where(x => x.StartsWith("KW  -", StringComparison.OrdinalIgnoreCase)).Select(x => x[5..].Trim())),
                Authors = authors,
                RawPayload = block
            };
            list.Add(_normalizer.Normalize(publication));
        }

        if (list.Count == 0)
        {
            throw new InvalidOperationException("RIS-выгрузка не содержит записей.");
        }

        return list;
    }

    private IReadOnlyList<ProviderPublication> ParseBibTeX(Stream stream)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var text = reader.ReadToEnd();
        var entries = text.Split('@', StringSplitOptions.RemoveEmptyEntries);
        var list = new List<ProviderPublication>();
        var index = 0;
        foreach (var entry in entries)
        {
            if (!entry.Contains('{', StringComparison.Ordinal))
            {
                continue;
            }

            index++;
            string Field(string name)
            {
                var marker = name + "=";
                var start = entry.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
                if (start < 0)
                {
                    return "";
                }

                start = entry.IndexOf('{', start);
                var end = entry.IndexOf('}', start + 1);
                return start >= 0 && end > start ? entry[(start + 1)..end].Trim() : "";
            }

            var keyStart = entry.IndexOf('{') + 1;
            var keyEnd = entry.IndexOf(',', keyStart);
            var key = keyEnd > keyStart ? entry[keyStart..keyEnd].Trim() : $"bib-{index:D4}";
            var authors = Field("author").Split([" and ", " AND "], StringSplitOptions.RemoveEmptyEntries)
                .Select((name, order) => new ProviderAuthor { FullName = name.Trim(), AuthorOrder = order + 1 })
                .Where(x => !string.IsNullOrWhiteSpace(x.FullName))
                .ToList();
            var publication = new ProviderPublication
            {
                ExternalId = key,
                Title = Field("title"),
                Year = int.TryParse(Field("year"), out var year) ? year : null,
                PublicationType = entry.StartsWith("article", StringComparison.OrdinalIgnoreCase) ? "Article"
                    : entry.StartsWith("book", StringComparison.OrdinalIgnoreCase) ? "Monograph"
                    : entry.StartsWith("inproceedings", StringComparison.OrdinalIgnoreCase) ? "Conference"
                    : "Article",
                Journal = Field("journal"),
                Publisher = Field("publisher"),
                Volume = Field("volume"),
                Issue = Field("number"),
                PagesFrom = Field("pages").Split('-', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault(),
                PagesTo = Field("pages").Split('-', StringSplitOptions.RemoveEmptyEntries).Skip(1).FirstOrDefault(),
                Doi = Field("doi"),
                Language = "ru",
                Authors = authors,
                RawPayload = "@" + entry
            };
            if (string.IsNullOrWhiteSpace(publication.Title))
            {
                publication.Title = $"BibTeX запись {index}";
            }

            list.Add(_normalizer.Normalize(publication));
        }

        if (list.Count == 0)
        {
            throw new InvalidOperationException("BibTeX-выгрузка не содержит записей.");
        }

        return list;
    }

    private static string? Value(XElement node, params string[] names)
    {
        foreach (var name in names)
        {
            var child = node.Elements().FirstOrDefault(x => x.Name.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (child is not null && !string.IsNullOrWhiteSpace(child.Value))
            {
                return child.Value.Trim();
            }

            var attribute = node.Attributes().FirstOrDefault(x => x.Name.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (attribute is not null && !string.IsNullOrWhiteSpace(attribute.Value))
            {
                return attribute.Value.Trim();
            }
        }

        return null;
    }

    private static string MapRisType(string? type) => type?.ToUpperInvariant() switch
    {
        "BOOK" => "Monograph",
        "CHAP" => "StudyGuide",
        "CONF" or "CPAPER" => "Conference",
        _ => "Article"
    };
}
