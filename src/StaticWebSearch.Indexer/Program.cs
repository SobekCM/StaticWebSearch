using Microsoft.Extensions.Configuration;
using StaticWebSearch.Core.Indexing;
using StaticWebSearch.Core.Solr;

if (Array.Exists(args, a => a is "--help" or "-h"))
{
    PrintUsage();
    return 0;
}

var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: true)
    .AddEnvironmentVariables()
    .Build();

var configuredSites = config.GetSection("Sites").Get<List<SiteConfig>>() ?? [];
var configuredSolrUrl = config["Solr:BaseUrl"];
var solrUsername = config["Solr:Username"];
var solrPassword = config["Solr:Password"];

string? website = null;
string? rootFolder = null;
string? baseUrl = null;
string? solrUrl = null;
var fileName = "default.html";
var dryRun = false;

for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--site":
            website = RequireValue(args, ref i, "--site");
            break;
        case "--root":
            rootFolder = RequireValue(args, ref i, "--root");
            break;
        case "--base-url":
            baseUrl = RequireValue(args, ref i, "--base-url");
            break;
        case "--solr-url":
            solrUrl = RequireValue(args, ref i, "--solr-url");
            break;
        case "--file-name":
            fileName = RequireValue(args, ref i, "--file-name");
            break;
        case "--dry-run":
            dryRun = true;
            break;
        case "--list-sites":
            ListConfiguredSites(configuredSites);
            return 0;
        default:
            Console.Error.WriteLine($"Unknown argument: {args[i]}");
            PrintUsage();
            return 1;
    }
}

if (website is null)
{
    Console.Error.WriteLine("Missing required argument: --site");
    PrintUsage();
    return 1;
}

// Fall back to appsettings.json's Sites[] entry for this site name, for anything not
// explicitly overridden on the command line - this is what lets a scheduled/automated
// invocation just be "StaticWebSearch.Indexer --site sobekrepository.org" with
// everything else already sitting in config.
var configuredSite = configuredSites.Find(s => string.Equals(s.Name, website, StringComparison.OrdinalIgnoreCase));
rootFolder ??= configuredSite?.Root;
baseUrl ??= configuredSite?.BaseUrl;
solrUrl ??= configuredSolrUrl;

if (string.IsNullOrWhiteSpace(rootFolder) || string.IsNullOrWhiteSpace(baseUrl) || (string.IsNullOrWhiteSpace(solrUrl) && !dryRun))
{
    Console.Error.WriteLine($"Could not resolve root/base-url/solr-url for site '{website}'.");
    Console.Error.WriteLine("Either add it to appsettings.json's \"Sites\" array, or pass --root/--base-url/--solr-url explicitly.");
    return 1;
}

if (!Directory.Exists(rootFolder))
{
    Console.Error.WriteLine($"Root folder not found: {rootFolder}");
    return 1;
}

Console.WriteLine($"Indexing site '{website}' from '{rootFolder}' (file pattern: {fileName})...");
var stopwatch = System.Diagnostics.Stopwatch.StartNew();

var documents = SiteIndexer.BuildDocuments(website, rootFolder, baseUrl, fileName);
Console.WriteLine($"Found {documents.Count} page(s) in {stopwatch.ElapsedMilliseconds}ms.");

if (dryRun)
{
    foreach (var doc in documents)
    {
        Console.WriteLine($"  {doc.Url}  \"{doc.Title}\"  ({doc.Body.Length} chars body)  modified {doc.Modified:u}");
    }
    Console.WriteLine("Dry run only - nothing sent to Solr.");
    return 0;
}

var solrOptions = new SolrOptions
{
    BaseUrl = solrUrl!,
    Username = solrUsername,
    Password = solrPassword,
    CertificateSha256 = config["Solr:CertificateSha256"],
};
using var http = new HttpClient(SolrHttp.CreateHandler(solrOptions));
var indexClient = new SolrIndexClient(http, solrOptions);

Console.WriteLine($"Solr: {solrUrl}");
Console.WriteLine($"Deleting existing documents for website '{website}'...");
await indexClient.DeleteByWebsiteAsync(website);

Console.WriteLine("Uploading new documents...");
await indexClient.AddDocumentsAsync(documents);

Console.WriteLine($"Done in {stopwatch.ElapsedMilliseconds}ms.");
return 0;

static string RequireValue(string[] args, ref int i, string flag)
{
    if (i + 1 >= args.Length)
    {
        throw new ArgumentException($"Missing value for {flag}");
    }
    return args[++i];
}

static void ListConfiguredSites(List<SiteConfig> sites)
{
    if (sites.Count == 0)
    {
        Console.WriteLine("No sites configured in appsettings.json.");
        return;
    }

    Console.WriteLine("Configured sites:");
    foreach (var s in sites)
    {
        Console.WriteLine($"  {s.Name}  root={s.Root}  base-url={s.BaseUrl}");
    }
}

static void PrintUsage()
{
    Console.WriteLine("""
        StaticWebSearch Indexer
        Crawls a deployed static site's source files and (re)indexes them into Solr
        under the given website name, so one Solr core can serve multiple static sites.

        Site definitions (name/root folder/base URL) and the Solr URL are normally read
        from appsettings.json's "Solr" and "Sites" sections - any of --root, --base-url,
        --solr-url on the command line overrides the configured value for that run.

        Usage:
          StaticWebSearch.Indexer --site <name> [--root <folder>] [--base-url <https://...>] [--solr-url <http://solr-host/solr/core>] [--file-name default.html] [--dry-run]
          StaticWebSearch.Indexer --list-sites

        Examples:
          StaticWebSearch.Indexer --site sobekrepository.org
          StaticWebSearch.Indexer --site sobekrepository.org --dry-run
          StaticWebSearch.Indexer --site sobekdigital.com --root C:\sites\sobekdigital
        """);
}

file sealed class SiteConfig
{
    public string Name { get; set; } = "";
    public string Root { get; set; } = "";
    public string BaseUrl { get; set; } = "";
}
