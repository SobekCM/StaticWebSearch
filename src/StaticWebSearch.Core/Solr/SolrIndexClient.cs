using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using StaticWebSearch.Core.Models;

namespace StaticWebSearch.Core.Solr;

/// <summary>
/// Writes documents to Solr's JSON /update handler. Deliberately does a full
/// delete-by-website + re-add on every run rather than diffing - at a few hundred
/// documents per site that's cheap, and it's much simpler than tracking what changed.
/// </summary>
public sealed class SolrIndexClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly HttpClient _http;
    private readonly string _baseUrl;

    public SolrIndexClient(HttpClient http, SolrOptions options)
    {
        _http = http;
        _baseUrl = options.BaseUrl.TrimEnd('/');
        _http.DefaultRequestHeaders.Authorization = options.ToAuthorizationHeader();
    }

    public async Task DeleteByWebsiteAsync(string website, CancellationToken ct = default)
    {
        var payload = new DeleteCommand(new DeleteQuery($"website:\"{website}\""));
        await PostAsync(payload, ct);
    }

    public async Task AddDocumentsAsync(IReadOnlyList<SearchDocument> documents, CancellationToken ct = default)
    {
        if (documents.Count == 0) return;

        var docs = documents.Select(d => new SolrDocumentDto
        {
            Id = d.Id,
            Website = d.Website,
            Url = d.Url,
            Title = d.Title,
            Body = d.Body,
            Modified = d.Modified,
        });

        await PostAsync(docs, ct);
    }

    private async Task PostAsync<T>(T payload, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(payload, JsonOptions);
        using var content = new StringContent(json, Encoding.UTF8);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

        using var response = await _http.PostAsync($"{_baseUrl}/update?commit=true", content, ct);
        response.EnsureSuccessStatusCode();
    }

    private sealed class SolrDocumentDto
    {
        [JsonPropertyName("id")] public required string Id { get; init; }
        [JsonPropertyName("website")] public required string Website { get; init; }
        [JsonPropertyName("url")] public required string Url { get; init; }
        [JsonPropertyName("title")] public required string Title { get; init; }
        [JsonPropertyName("body")] public required string Body { get; init; }
        [JsonPropertyName("modified")] public DateTime Modified { get; init; }
    }

    private sealed record DeleteCommand(
        [property: JsonPropertyName("delete")] DeleteQuery Delete);

    private sealed record DeleteQuery(
        [property: JsonPropertyName("query")] string Query);
}
