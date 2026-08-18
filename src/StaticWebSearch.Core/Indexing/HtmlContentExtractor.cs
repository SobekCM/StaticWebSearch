using System.Net;
using System.Text.RegularExpressions;

namespace StaticWebSearch.Core.Indexing;

public sealed class ExtractedPage
{
    public string Title { get; init; } = "";
    public string Description { get; init; } = "";
    public string BodyText { get; init; } = "";
}

/// <summary>
/// Pulls indexable content out of a raw page source file - deliberately reading the
/// *source* HTML (pre-SSI) rather than crawling the live rendered page. Since SSI
/// includes are resolved by the web server at request time, the raw source file only
/// ever contains the short "&lt;!--#include virtual=... --&gt;" directive itself, not the
/// header/footer/nav content those includes pull in - so stripping just that directive
/// is enough to avoid indexing repeated boilerplate. That also means the same logic
/// works across sites with completely different page templates: there's no need to know
/// any given site's particular "content wrapper" div/class/id convention, since the only
/// thing that needs excluding from the raw source is the include directives themselves.
/// </summary>
public static partial class HtmlContentExtractor
{
    [GeneratedRegex(@"<title>(.*?)</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex TitleRegex();

    [GeneratedRegex(@"<meta\s+name=""description""\s+content=""([^""]*)""\s*/?>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex DescriptionRegex();

    [GeneratedRegex(@"<body[^>]*>(.*)</body>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex BodyRegex();

    [GeneratedRegex(@"<!--\s*#include\s+virtual\s*=\s*[""'][^""']*[""']\s*-->", RegexOptions.IgnoreCase)]
    private static partial Regex SsiIncludeRegex();

    [GeneratedRegex(@"<script\b[^>]*>.*?</script>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex ScriptRegex();

    [GeneratedRegex(@"<style\b[^>]*>.*?</style>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex StyleRegex();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex TagRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    public static ExtractedPage Extract(string html)
    {
        var titleMatch = TitleRegex().Match(html);
        var title = titleMatch.Success ? WebUtility.HtmlDecode(titleMatch.Groups[1].Value).Trim() : "";

        var descriptionMatch = DescriptionRegex().Match(html);
        var description = descriptionMatch.Success ? WebUtility.HtmlDecode(descriptionMatch.Groups[1].Value).Trim() : "";

        var bodyMatch = BodyRegex().Match(html);
        var body = bodyMatch.Success ? bodyMatch.Groups[1].Value : "";

        body = SsiIncludeRegex().Replace(body, "");
        body = ScriptRegex().Replace(body, "");
        body = StyleRegex().Replace(body, "");

        var bodyText = CleanText(body);

        return new ExtractedPage
        {
            Title = title,
            Description = description,
            BodyText = bodyText,
        };
    }

    private static string CleanText(string html)
    {
        var noTags = TagRegex().Replace(html, " ");
        var decoded = WebUtility.HtmlDecode(noTags);
        return WhitespaceRegex().Replace(decoded, " ").Trim();
    }
}
