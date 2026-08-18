# StaticWebSearch

A small, dependency-light search stack for static HTML sites, backed by Solr.

It exists to add site search to sites that have no server-side application behind
them (in this case, sites served by IIS with Server-Side Includes, no database, no
CMS) without exposing Solr itself to the public internet.

The project has two independently-deployable pieces sharing one Solr core:

- **`StaticWebSearch.Indexer`** - a command-line tool that crawls a site's *source*
  HTML files on disk and (re)indexes them into Solr.
- **`StaticWebSearch.SearchApi`** - a minimal ASP.NET Core web API that queries Solr
  and returns plain JSON results. It's the only thing that ever talks to Solr on the
  public side; browsers never see Solr's address or its response format.

`StaticWebSearch.Core` holds the logic shared by both: HTML content extraction, the
Solr HTTP clients, and the document/result models.

## Why it reads files from disk instead of crawling the live site

The indexer walks a site's *source* folder (e.g. over a read-only network share to
the deployed site root) rather than crawling the rendered pages over HTTP. Static
pages here are assembled from IIS Server-Side Includes
(`<!--#include virtual="..." -->`) for header/footer/navigation - if the indexer
crawled the *rendered* output, every single page's indexed text would be polluted
with the same repeated header/footer/nav boilerplate, drowning out the actual page
content in search results. Reading the raw source file sidesteps this entirely:
an unresolved SSI directive is just a short one-line comment in the source, not the
content it will eventually pull in, so stripping that one line is enough - no
per-site knowledge of a "content wrapper" div/class is required.

## Important restriction: only `default.html` is indexed

The indexer only looks for files named **`default.html`** (`Directory.EnumerateFiles`
with that exact file name, recursively) - see
[`SiteIndexer.BuildDocuments`](src/StaticWebSearch.Core/Indexing/SiteIndexer.cs).
Each folder's `default.html` is treated as that folder's page, and the folder path
becomes the page's URL. Any other `.html` file in the tree (old/archived copies,
alternate versions, etc.) is invisible to the indexer. If a site's layout doesn't
follow the "one `default.html` per URL folder" convention, it won't be indexed
correctly without changing this file pattern (the indexer does accept a
`--file-name` override, but the tool has only been used with the default).

## How indexing works

1. Recursively find every `default.html` under the configured root folder.
2. For each file, derive its URL from its folder path relative to the root, and
   extract title / meta description / body text from the raw HTML
   (see [`HtmlContentExtractor`](src/StaticWebSearch.Core/Indexing/HtmlContentExtractor.cs)).
3. Build one Solr document per page, with `id` set to `"{website}:{urlPath}"` so
   multiple sites can safely share the same Solr core without colliding.
4. On each run, delete all existing documents for that `website` and re-add the
   freshly built set (a full replace, not an incremental diff - simple, and cheap
   enough at a few hundred pages per site).

```
StaticWebSearch.Indexer --site sobekrepository.org
StaticWebSearch.Indexer --site sobekrepository.org --dry-run
StaticWebSearch.Indexer --list-sites
```

Site definitions (name, root folder, base URL) and the Solr URL normally live in
`appsettings.json`'s `Solr`/`Sites` sections, so a scheduled/automated run can just
be `StaticWebSearch.Indexer --site <name>`. Anything can also be overridden with
`--root`, `--base-url`, or `--solr-url` for one-off/manual runs.

## How searching works

Each `StaticWebSearch.SearchApi` deployment is dedicated to exactly one website -
its own `appsettings.json` sets which one via `Site`. A separate instance is
deployed per site (e.g. one reverse-proxied under `sobekrepository.org/api`, another
under `sobekdigital.com/api`), so a caller can never search or probe a site other
than the one that instance fronts, and there's no client-supplied "which site"
parameter to worry about.

```
GET /search?q=<query>&page=1&pageSize=20
```

returns:

```json
{
  "page": 1,
  "pageSize": 20,
  "totalResults": 143,
  "results": [
    { "title": "...", "url": "...", "snippet": "...<mark>...</mark>...", "modified": "..." }
  ]
}
```

`snippet` comes from Solr highlighting on the `body` field, with matched terms
wrapped in `<mark>...</mark>`. Nothing in any response reveals Solr's own schema,
error details, or address - failures collapse to a generic 503.

## Solr

`solr/schema.xml` (classic schema, not managed-schema) defines the shared core:
`id`, `website`, `url`, `title`, `body` (with term vectors/positions/offsets for
highlighting), and `modified` (a `pdate`, taken directly from each source file's
filesystem last-write time - see the caveat below). One core serves every indexed
site; documents are told apart by the `website` field and the composite `id`.

**Caveat on `modified`:** since it's the file's last-write timestamp, it only means
something if the file's timestamp reflects a genuine content edit. A wholesale
redeploy or copy method that doesn't preserve timestamps (e.g. a plain `robocopy`
without `/COPY:DAT`) will stamp every file with "now" and erase any real freshness
signal.

## Projects

| Project | Type | Purpose |
|---|---|---|
| `StaticWebSearch.Core` | class library | HTML extraction, Solr HTTP clients, shared models |
| `StaticWebSearch.Indexer` | console app | crawls a site's source files, (re)indexes into Solr |
| `StaticWebSearch.SearchApi` | ASP.NET Core minimal API | public-facing search endpoint for one site |

Targets .NET 10. No SolrNet or other Solr client library dependency - just
`HttpClient` and `System.Text.Json` against Solr's HTTP API directly.
