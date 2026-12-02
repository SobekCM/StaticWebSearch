using Microsoft.Extensions.Options;
using StaticWebSearch.Core.Models;
using StaticWebSearch.Core.Solr;

var builder = WebApplication.CreateBuilder(args);

// On Linux the API runs as a systemd service (Type=notify) behind nginx; this does nothing anywhere else.
builder.Host.UseSystemd();

builder.Services.Configure<SolrOptions>(builder.Configuration.GetSection("Solr"));
builder.Services.AddSingleton(sp => sp.GetRequiredService<IOptions<SolrOptions>>().Value);
builder.Services.AddHttpClient<SolrSearchClient>()
    .ConfigurePrimaryHttpMessageHandler(sp => SolrHttp.CreateHandler(sp.GetRequiredService<SolrOptions>()));

var allowedOrigins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .WithMethods("GET")
              .AllowAnyHeader();
    });
});

// Each SearchApi deployment is dedicated to exactly one website (a separate instance
// is deployed per site, e.g. one reverse-proxied under sobekrepository.org and another
// under sobekdigital.com). The site to search is therefore fixed by this instance's own
// config, never chosen by the caller - so a caller can't probe/search a site other than
// the one this deployment fronts.
var site = builder.Configuration["Site"]
    ?? throw new InvalidOperationException("Configuration is missing required 'Site' value.");

var app = builder.Build();

app.UseCors();

// Deliberately no Solr details in any response - only ever the mapped SearchResult
// shape, and generic messages on failure. Nothing here should ever let a caller
// distinguish "Solr is down" from "bad query" from "no results".
app.MapGet("/health", () => Results.Ok(new { status = "ok", site }));

app.MapGet("/search", async (string? q, int? page, int? pageSize, SolrSearchClient solr, ILoggerFactory loggerFactory) =>
{
    var logger = loggerFactory.CreateLogger("Search");

    var effectivePage = page is > 0 ? page.Value : 1;
    var effectivePageSize = pageSize is > 0 ? pageSize.Value : 20;

    if (string.IsNullOrWhiteSpace(q))
    {
        return Results.Ok(new SearchResultPage { Page = effectivePage, PageSize = effectivePageSize });
    }

    try
    {
        var results = await solr.SearchAsync(site, q, effectivePage, effectivePageSize);
        return Results.Ok(results);
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Search failed for site {Site}, query {Query}", site, q);
        return Results.Problem("Search is temporarily unavailable.", statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.Run();
