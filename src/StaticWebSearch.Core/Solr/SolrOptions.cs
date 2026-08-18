using System.Net.Http.Headers;
using System.Text;

namespace StaticWebSearch.Core.Solr;

/// <summary>
/// BaseUrl points at the collection/core, e.g. http://solr-internal:8983/solr/staticwebsearch
/// - never the public internet. Nothing in this project should ever be configured with
/// a Solr URL reachable from outside your network; the SearchApi is the only thing meant
/// to be public-facing.
/// </summary>
public sealed class SolrOptions
{
    public required string BaseUrl { get; init; }

    /// <summary>
    /// Optional HTTP Basic auth credentials for Solr. Leave both null while Solr has no
    /// auth configured; once it does, set both so SolrIndexClient/SolrSearchClient send
    /// an Authorization header on every request.
    /// </summary>
    public string? Username { get; init; }
    public string? Password { get; init; }

    public AuthenticationHeaderValue? ToAuthorizationHeader()
    {
        if (string.IsNullOrEmpty(Username) || string.IsNullOrEmpty(Password))
        {
            return null;
        }

        var raw = Encoding.UTF8.GetBytes($"{Username}:{Password}");
        return new AuthenticationHeaderValue("Basic", Convert.ToBase64String(raw));
    }
}
