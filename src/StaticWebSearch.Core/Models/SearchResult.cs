namespace StaticWebSearch.Core.Models;

/// <summary>
/// A single result returned to the caller of the search API. Deliberately narrow -
/// nothing here reveals anything about Solr's schema or internals.
/// </summary>
public sealed class SearchResult
{
    public string Title { get; init; } = "";
    public string Url { get; init; } = "";
    public string Snippet { get; init; } = "";
    public DateTime Modified { get; init; }
}
