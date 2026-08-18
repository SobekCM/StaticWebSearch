namespace StaticWebSearch.Core.Models;

/// <summary>
/// One page of search results, plus enough paging metadata for a caller to render
/// next/previous controls without knowing anything about Solr's start/rows model.
/// </summary>
public sealed class SearchResultPage
{
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalResults { get; init; }
    public IReadOnlyList<SearchResult> Results { get; init; } = Array.Empty<SearchResult>();
}
