namespace StaticWebSearch.Core.Models;

/// <summary>
/// A single indexed page, as sent to Solr. One Solr core serves multiple static
/// websites, distinguished by <see cref="Website"/>; <see cref="Id"/> is therefore
/// "{Website}:{UrlPath}" rather than just the path, so two sites can't collide.
/// </summary>
public sealed class SearchDocument
{
    public required string Id { get; init; }
    public required string Website { get; init; }
    public required string Url { get; init; }
    public required string Title { get; init; }
    public required string Body { get; init; }
    public DateTime Modified { get; init; }
}
