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

    /// <summary>
    /// Optional SHA-256 fingerprint of Solr's own certificate (hex; colons and spaces are ignored).
    /// Leave empty when Solr's certificate passes the normal checks. When set, a certificate that
    /// fails only the chain check is still accepted if it is exactly this certificate (see
    /// SolrHttp.CreateHandler) - for a self-signed certificate that the platform's checks refuse,
    /// such as .NET on Linux refusing one marked as a CA that may not sign certificates.
    /// </summary>
    public string? CertificateSha256 { get; init; }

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
