using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SmartUniversity.Elibrary.Api.Configuration;
using SmartUniversity.Elibrary.Api.DTOs;

namespace SmartUniversity.Elibrary.Api.Services.Integration;

public interface IScienceDeliveryClient
{
    Task<(bool Ok, ScienceImportResultDto? Result, string? Error, string? Raw)> DeliverAsync(
        ScienceImportBatchDto batch,
        string? bearerToken,
        CancellationToken cancellationToken);
}

public sealed class ScienceDeliveryClient : IScienceDeliveryClient
{
    private readonly HttpClient _http;
    private readonly ScienceIntegrationOptions _options;
    private readonly ILogger<ScienceDeliveryClient> _logger;

    public ScienceDeliveryClient(HttpClient http, IOptions<ScienceIntegrationOptions> options, ILogger<ScienceDeliveryClient> logger)
    {
        _http = http;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<(bool Ok, ScienceImportResultDto? Result, string? Error, string? Raw)> DeliverAsync(
        ScienceImportBatchDto batch,
        string? bearerToken,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Combine(_options.BaseUrl, _options.ImportPath))
        {
            Content = JsonContent.Create(batch)
        };
        if (!string.IsNullOrWhiteSpace(bearerToken))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
        }

        try
        {
            using var response = await _http.SendAsync(request, cancellationToken);
            var raw = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return (false, null, $"Science Service ответил {(int)response.StatusCode}.", raw);
            }

            var result = JsonSerializer.Deserialize<ScienceImportResultDto>(raw, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
            return (true, result, null, raw);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Не удалось передать пакет {BatchId} в Science", batch.ImportBatchId);
            return (false, null, "Science Service недоступен.", null);
        }
    }

    private static string Combine(string baseUrl, string path)
    {
        var root = baseUrl.TrimEnd('/') + "/";
        return new Uri(new Uri(root), path.TrimStart('/')).ToString();
    }
}

/// <summary>
/// Test/stub delivery that never calls a live Science host.
/// </summary>
public sealed class StubScienceDeliveryClient : IScienceDeliveryClient
{
    public bool FailNext { get; set; }

    public Task<(bool Ok, ScienceImportResultDto? Result, string? Error, string? Raw)> DeliverAsync(
        ScienceImportBatchDto batch,
        string? bearerToken,
        CancellationToken cancellationToken)
    {
        if (FailNext)
        {
            FailNext = false;
            return Task.FromResult<(bool, ScienceImportResultDto?, string?, string?)>((false, null, "Science Service недоступен.", null));
        }

        var result = new ScienceImportResultDto
        {
            ImportBatchId = batch.ImportBatchId,
            Received = batch.Publications.Count,
            Created = batch.Publications.Count,
            Status = "Completed"
        };
        var raw = JsonSerializer.Serialize(result);
        return Task.FromResult<(bool, ScienceImportResultDto?, string?, string?)>((true, result, null, raw));
    }
}
