using System.Text;
using System.Text.Json;
using StaticWebSearch.Core.Models;

namespace StaticWebSearch.Core.Solr;

/// <summary>
/// Read-only queries against Solr's /select handler. This is the only thing the public
/// SearchApi talks to - it never passes through raw Solr responses, only the mapped
/// SearchResult shape.
/// </summary>
public sealed class SolrSearchClient
{
    private readonly HttpClient _http;
    private readonly string _baseUrl;

    public SolrSearchClient(HttpClient http, SolrOptions options)
    {
        _http = http;
        _baseUrl = options.BaseUrl.TrimEnd('/');
        _http.DefaultRequestHeaders.Authorization = options.ToAuthorizationHeader();
    }

    public async Task<SearchResultPage> SearchAsync(
        string website, string query, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 50);

        if (string.IsNullOrWhiteSpace(query))
        {
            return new SearchResultPage { Page = page, PageSize = pageSize };
        }

        var escapedQuery = EscapeSolrQueryValue(query);
        var escapedWebsite = EscapeSolrQueryValue(website);

        var q = $"title:({escapedQuery})^3 OR body:({escapedQuery})";
        var fq = $"website:\"{escapedWebsite}\"";
        var start = (page - 1) * pageSize;

        var url = $"{_baseUrl}/select" +
                  $"?q={Uri.EscapeDataString(q)}" +
                  $"&fq={Uri.EscapeDataString(fq)}" +
                  $"&fl={Uri.EscapeDataString("id,title,url,modified")}" +
                  "&hl=true&hl.fl=body&hl.snippets=1" +
                  $"&hl.simple.pre={Uri.EscapeDataString("<mark>")}" +
                  $"&hl.simple.post={Uri.EscapeDataString("</mark>")}" +
                  $"&start={start}&rows={pageSize}&wt=json";

        using var response = await _http.GetAsync(url, ct);
        if (!response.IsSuccessStatusCode)
        {
            return new SearchResultPage { Page = page, PageSize = pageSize };
        }

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);

        var results = new List<SearchResult>();

        if (!doc.RootElement.TryGetProperty("response", out var responseElement) ||
            !responseElement.TryGetProperty("docs", out var docsElement))
        {
            return new SearchResultPage { Page = page, PageSize = pageSize };
        }

        var totalResults = responseElement.TryGetProperty("numFound", out var numFoundProp)
            ? numFoundProp.GetInt32()
            : 0;

        var hasHighlighting = doc.RootElement.TryGetProperty("highlighting", out var highlighting);

        foreach (var docElement in docsElement.EnumerateArray())
        {
            var id = docElement.TryGetProperty("id", out var idProp) ? idProp.GetString() ?? "" : "";
            var title = docElement.TryGetProperty("title", out var titleProp) ? titleProp.GetString() ?? "" : "";
            var docUrl = docElement.TryGetProperty("url", out var urlProp) ? urlProp.GetString() ?? "" : "";
            var modified = docElement.TryGetProperty("modified", out var modifiedProp) &&
                           modifiedProp.ValueKind != JsonValueKind.Null
                ? modifiedProp.GetDateTime()
                : default;

            var snippet = "";
            if (hasHighlighting &&
                highlighting.TryGetProperty(id, out var hlDoc) &&
                hlDoc.TryGetProperty("body", out var bodyHl) &&
                bodyHl.ValueKind == JsonValueKind.Array &&
                bodyHl.GetArrayLength() > 0)
            {
                snippet = bodyHl[0].GetString() ?? "";
            }

            results.Add(new SearchResult
            {
                Title = title,
                Url = docUrl,
                Snippet = snippet,
                Modified = modified,
            });
        }

        return new SearchResultPage
        {
            Page = page,
            PageSize = pageSize,
            TotalResults = totalResults,
            Results = results,
        };
    }

    /// <summary>
    /// Escapes Lucene/Solr query-syntax special characters so user input can't break out
    /// of the q=/fq= clauses we build around it.
    /// </summary>
    private static string EscapeSolrQueryValue(string value)
    {
        const string specialChars = "+-&|!(){}[]^\"~*?:\\/";
        var sb = new StringBuilder(value.Length * 2);
        foreach (var c in value)
        {
            if (specialChars.IndexOf(c) >= 0)
            {
                sb.Append('\\');
            }
            sb.Append(c);
        }
        return sb.ToString();
    }
}
