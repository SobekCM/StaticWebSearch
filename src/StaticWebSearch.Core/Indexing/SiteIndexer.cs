using StaticWebSearch.Core.Models;

namespace StaticWebSearch.Core.Indexing;

/// <summary>
/// Walks a deployed static site's folder tree and builds one SearchDocument per page.
/// Works from files on disk, not by crawling the live (SSI-rendered) site - see
/// HtmlContentExtractor for why that distinction matters.
/// </summary>
public static class SiteIndexer
{
    public static IReadOnlyList<SearchDocument> BuildDocuments(
        string website,
        string rootFolder,
        string baseUrl,
        string fileName = "default.html")
    {
        var documents = new List<SearchDocument>();
        var root = Path.GetFullPath(rootFolder);
        var trimmedBaseUrl = baseUrl.TrimEnd('/');

        foreach (var filePath in Directory.EnumerateFiles(root, fileName, SearchOption.AllDirectories))
        {
            var directory = Path.GetDirectoryName(filePath) ?? root;
            var relativeDir = directory.Length > root.Length
                ? directory[root.Length..].Replace('\\', '/').Trim('/')
                : "";

            var urlPath = relativeDir.Length == 0 ? "/" : $"/{relativeDir}/";
            var absoluteUrl = $"{trimmedBaseUrl}{urlPath}";

            var html = File.ReadAllText(filePath);
            var extracted = HtmlContentExtractor.Extract(html);

            var bodyParts = new[] { extracted.Title, extracted.Description, extracted.BodyText }
                .Where(s => !string.IsNullOrWhiteSpace(s));

            documents.Add(new SearchDocument
            {
                Id = $"{website}:{urlPath}",
                Website = website,
                Url = absoluteUrl,
                Title = string.IsNullOrWhiteSpace(extracted.Title) ? urlPath : extracted.Title,
                Body = string.Join(" ", bodyParts),
                Modified = File.GetLastWriteTimeUtc(filePath),
            });
        }

        return documents;
    }
}
