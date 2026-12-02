using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace StaticWebSearch.Core.Solr;

/// <summary>
/// The HTTP handler both the SearchApi and the Indexer talk to Solr through.
/// </summary>
public static class SolrHttp
{
    /// <summary>
    /// A handler that checks Solr's certificate the normal way, and, only when
    /// <see cref="SolrOptions.CertificateSha256"/> is set, also accepts that one certificate when
    /// the only problem is its chain. A certificate for another name, or no certificate, is always refused.
    /// </summary>
    public static HttpMessageHandler CreateHandler(SolrOptions options)
    {
        var handler = new SocketsHttpHandler();

        var pinned = Normalize(options.CertificateSha256);
        if (pinned.Length > 0)
        {
            handler.SslOptions.RemoteCertificateValidationCallback = (_, certificate, _, errors) =>
            {
                if (errors == SslPolicyErrors.None)
                {
                    return true;
                }
                if (errors != SslPolicyErrors.RemoteCertificateChainErrors || certificate is null)
                {
                    return false;
                }
                using var cert = new X509Certificate2(certificate);
                var actual = Convert.ToHexString(cert.GetCertHash(HashAlgorithmName.SHA256));
                return string.Equals(actual, pinned, StringComparison.OrdinalIgnoreCase);
            };
        }

        return handler;
    }

    private static string Normalize(string? fingerprint) =>
        string.IsNullOrWhiteSpace(fingerprint)
            ? ""
            : new string(fingerprint.Where(Uri.IsHexDigit).ToArray()).ToUpperInvariant();
}
