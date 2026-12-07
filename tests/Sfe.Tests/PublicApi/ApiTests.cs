using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.PublicApi;

/// <summary>
/// The web client and the API documentation as the server serves them: pages, security headers, no external
/// resources, the settings dialog matching <c>/api/settings</c>.
/// </summary>
[TestClass]
public sealed class ApiTests
{
    private TestLibrary _library = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        _factory = ApiClients.CreateFactory(_library);
        // Signed in as the server administrator the setup creates: every right.
        _client = await ApiClients.SetUpAsync(_factory, Token);
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
        _library.Dispose();
    }

    [TestMethod]
    [DataRow("/")]
    [DataRow($"{V1}/config")]
    [DataRow($"{V1}/missing")]
    public async Task EveryAnswerCarriesTheSecurityHeaders(string url)
    {
        using var visitor = ApiClients.Create(_factory);
        foreach (var client in new[] { _client, visitor })
        {
            using var response = await client.GetAsync(url, Token);

            Assert.AreEqual("nosniff", string.Join(',', response.Headers.GetValues("X-Content-Type-Options")), url);
            Assert.AreEqual("DENY", string.Join(',', response.Headers.GetValues("X-Frame-Options")), url);
            Assert.AreEqual("same-origin", string.Join(',', response.Headers.GetValues("Referrer-Policy")), url);
            Assert.AreEqual(
                Otools.Net.Sfe.Api.Security.ExposureChecks.SecurityHeaders.AppPolicy,
                string.Join(';', response.Headers.GetValues("Content-Security-Policy")),
                url
            );
        }
    }

    [TestMethod]
    public async Task TheWebClientHasNoInlineScripts()
    {
        // The app's policy runs only the app's own script files: an inline script would not run.
        using var response = await _client.GetAsync("/", Token);
        var html = await response.Content.ReadAsStringAsync(Token);

        Assert.DoesNotMatchRegex(
            new System.Text.RegularExpressions.Regex(
                @"<script(?![^>]*\ssrc=)[^>]*>",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase
            ),
            html
        );
        Assert.DoesNotMatchRegex(
            new System.Text.RegularExpressions.Regex(
                @"\son[a-z]+\s*=",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase
            ),
            html
        );
    }

    [TestMethod]
    public async Task EverySettingOfTheClientsSettingsDialogExists()
    {
        // The tabs of settings-schema.ts (in settings/tabs/ and beside their feature) name settings by their path
        // in /api/settings `values`: a renamed or removed one would show empty and be sent back under a key the server
        // ignores.
        var app = Path.GetFullPath(
            Path.Combine(Path.GetDirectoryName(SourceFile())!, "..", "..", "..", "src", "Sfe.Web", "src", "app")
        );
        var tabs = Path.Combine(app, "settings", "tabs");
        string[] schemaFiles =
        [
            Path.Combine(app, "settings", "settings-schema.ts"),
            Path.Combine(app, "tokens", "token-settings.ts"),
            Path.Combine(app, "connections", "connection-settings.ts"),
            .. Directory.Exists(tabs) ? Directory.GetFiles(tabs, "*.ts") : Array.Empty<string>(),
        ];
        if (schemaFiles.FirstOrDefault(file => !File.Exists(file)) is { } absent)
            Assert.Inconclusive($"Sources not found at {absent}.");
        var schemaText = string.Concat(
            await Task.WhenAll(schemaFiles.Select(file => File.ReadAllTextAsync(file, Token)))
        );
        var fields = System
            .Text.RegularExpressions.Regex.Matches(
                schemaText,
                // An entry on one line or one property per line; a label in either quotes or in $localize`…`.
                @"\{\s*key: '(?<key>[\w.]+)',\s*label: (?:'[^']*'|""[^""]*""|\$localize`[^`]*`),\s*"
                    + @"type: '(?<type>[\w-]+)'(?<numeric>,\s*numeric: true)?"
            )
            // A select of numbers (`numeric: true`) holds numbers.
            .Select(m =>
                (Key: m.Groups["key"].Value, Type: m.Groups["numeric"].Success ? "number" : m.Groups["type"].Value)
            )
            .Where(f => f.Type != "preset")
            .ToList();
        using var settings = JsonDocument.Parse(await _client.GetStringAsync($"{V1}/settings", Token));
        var values = settings.RootElement.GetProperty("values");

        Assert.IsGreaterThan(30, fields.Count, "The schema's fields were not found: the pattern may need updating.");
        Assert.Contains("security.accessTokens.maxLifetimeDays", fields.Select(f => f.Key).ToList());
        var missing = fields.Where(f => !TryGet(values, f.Key, out _)).Select(f => f.Key).ToList();
        Assert.IsEmpty(missing, "Settings unknown to the server: " + string.Join(", ", missing));

        foreach (var (key, type) in fields)
        {
            TryGet(values, key, out var value);
            var expected = type switch
            {
                "number" => [JsonValueKind.Number],
                "checkbox" => [JsonValueKind.True, JsonValueKind.False],
                "list" or "extensions" or "multi-select" => [JsonValueKind.Array, JsonValueKind.Null],
                _ => new[] { JsonValueKind.String, JsonValueKind.Null },
            };
            Assert.Contains(
                value.ValueKind,
                expected,
                $"{key} is a {type} field but the server sends {value.ValueKind}."
            );
        }

        static bool TryGet(JsonElement element, string path, out JsonElement value)
        {
            value = element;
            foreach (var part in path.Split('.'))
            {
                if (value.ValueKind != JsonValueKind.Object || !value.TryGetProperty(part, out value))
                    return false;
            }

            return true;
        }
    }

    [TestMethod]
    public async Task ServesTheWebClientAndOpenApi()
    {
        // The PostgreSQL job of CI builds without the client (SfeSkipWebClient): the job beside it tests it.
        var wwwroot = Path.Combine(Path.GetDirectoryName(SourceFile())!, "..", "..", "..", "src", "Sfe.Api", "wwwroot");
        if (!File.Exists(Path.Combine(wwwroot, "index.html")))
            Assert.Inconclusive($"The web client isn't built ({Path.GetFullPath(wwwroot)}).");

        var html = await _client.GetStringAsync("/", Token);
        StringAssert.Contains(html, "<sfe-root");

        // The client's other pages, opened or reloaded at their own address.
        foreach (
            var page in new[] { "/admin?section=tasks&page=history", "/config?section=tags", "/player?path=a.mkv" }
        )
        {
            StringAssert.Contains(await _client.GetStringAsync(page, Token), "<sfe-root", page);
        }

        var openApi = await _client.GetStringAsync("/openapi/v1.json", Token);
        StringAssert.Contains(openApi, $"{V1}/search");
    }

    [TestMethod]
    public async Task ApiDocsNeverCallExternalServices()
    {
        // Swagger UI's pages are outside the API's versions (ApiRoutes.Docs).
        var html = await _client.GetStringAsync("/api/docs/index.html", Token);

        // Every script, style and icon of the Swagger UI page is relative, i.e. served by the app itself.
        var assets = System
            .Text.RegularExpressions.Regex.Matches(html, "(?:src|href)=\"([^\"]+)\"")
            .Select(m => m.Groups[1].Value)
            .ToList();
        Assert.IsNotEmpty(assets);
        foreach (var asset in assets)
        {
            Assert.DoesNotContain("//", asset, $"{asset} is not served by the application.");
            using var response = await _client.GetAsync("/api/docs/" + asset.TrimStart('.', '/'), Token);
            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, asset);
        }

        // No validator URL: Swagger UI would send the OpenAPI document to validator.swagger.io for its badge.
        var script = await _client.GetStringAsync("/api/docs/index.js", Token);
        StringAssert.Contains(script, "\"url\":\"../../openapi/v1.json\"");
        Assert.DoesNotContain("\"validatorUrl\":\"", script);
    }

    [TestMethod]
    public void WebClientHasNoExternalResources()
    {
        // tests/Sfe.Tests/PublicApi/ApiTests.cs -> repository root, wherever the build output goes.
        var src = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(SourceFile())!, "..", "..", "..", "src"));
        var web = Path.Combine(src, "Sfe.Web");
        var wwwroot = Path.Combine(src, "Sfe.Api", "wwwroot");
        if (!Directory.Exists(web))
            Assert.Inconclusive($"Sources not found at {web}.");

        // The client's own sources, then the built client: the framework's bundled error messages name its
        // documentation site (text shown to developers, never requested). pdf.js parses links against the dummy bases
        // example.com and foo.bar (never fetched), names the XUL namespace (www.mozilla.org), and its pictures carry
        // the MPL's address (mozilla.org) in a comment. epub.js names the EPUB and Dublin Core namespaces
        // (www.idpf.org, purl.org), jszip and the bundler's CommonJS shim link their docs in error messages
        // (stuk.github.io, rolldown.rs). Ruffle (flash/ruffle/) links its site and its project (ruffle.rs, github.com)
        // in its error panel: links, not requests, which its frame can't even follow (no allow-popups). docx-preview
        // names the Office Open XML namespaces and relationship types (schemas.openxmlformats.org,
        // schemas.microsoft.com): identifiers it compares, never fetched. SheetJS (the spreadsheet view's chunk) names
        // the same and OpenDocument's namespaces (openoffice.org, docs.oasis-open.org, purl.oclc.org, its own
        // sheetjs.openxmlformats.org) and writes its site (sheetjs.com) into the files it makes: never fetched.
        // three.js (the 3D model view's chunk) tests addresses with `/^(https?:)?\/\//i.test(url)`, which the
        // pattern reads as the host `i.test` (a reserved name, RFC 2606).
        // Hosts are matched whole (the pattern doesn't take paths). The sources may name example.com (reserved for
        // examples, RFC 2606): the placeholder of SFE's address for links.
        var offenders = ExternalUrls(Path.Combine(web, "src"), [".ts", ".html", ".css"], ["example.com/"])
            .Concat(ExternalUrls(Path.Combine(web, "public"), [".html", ".js", ".css", ".svg"], []))
            .Concat(
                Directory.Exists(wwwroot)
                    ? ExternalUrls(
                        wwwroot,
                        [".html", ".js", ".css", ".svg"],
                        [
                            "angular.dev/",
                            "example.com",
                            "foo.bar",
                            "www.mozilla.org",
                            "mozilla.org",
                            "www.idpf.org",
                            "purl.org",
                            "stuk.github.io",
                            "rolldown.rs",
                            "ruffle.rs",
                            "github.com",
                            "schemas.openxmlformats.org",
                            "schemas.microsoft.com",
                            "openoffice.org",
                            "docs.oasis-open.org",
                            "purl.oclc.org",
                            "sheetjs.openxmlformats.org",
                            "sheetjs.com",
                            "i.test",
                        ]
                    )
                    : []
            )
            .ToList();

        Assert.IsEmpty(offenders, "External resources found:\n" + string.Join('\n', offenders));
    }

    /// <summary>
    /// Absolute URLs (scripts, styles, fonts, fetches) in the files of <paramref name="root"/>, except XML namespaces,
    /// which are identifiers, not requests, and those starting with one of <paramref name="allowed"/>.
    /// </summary>
    /// <summary>
    /// A <c>.local</c> name (RFC 6762) is found by mDNS on the local network, never on the internet: the name SFE
    /// announces (<c>http://sfe.local:5080</c>).
    /// </summary>
    private static bool IsOnTheLocalNetwork(string url) =>
        url.TrimEnd('/').EndsWith(".local", StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<string> ExternalUrls(string root, string[] extensions, string[] allowed)
    {
        var external = new System.Text.RegularExpressions.Regex(
            @"(?<![\w.])(https?:)?//[a-z0-9-]+(\.[a-z0-9-]+)+/?",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase
        );
        return Directory
            .EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Where(f => extensions.Contains(Path.GetExtension(f)))
            .SelectMany(f =>
                File.ReadLines(f)
                    .SelectMany(
                        (line, i) =>
                            external
                                .Matches(line)
                                .Select(m => m.Value)
                                .Where(url =>
                                    !url.Contains("www.w3.org", StringComparison.OrdinalIgnoreCase)
                                    && !IsOnTheLocalNetwork(url)
                                    && !allowed.Any(prefix =>
                                        Allowed(
                                            System.Text.RegularExpressions.Regex.Replace(url, "^(https?:)?//", ""),
                                            prefix
                                        )
                                    )
                                )
                                .Select(url => $"{Path.GetRelativePath(root, f)}:{i + 1}: {url}")
                    )
            );

        // `host/path/` allows what starts with it; a bare `host` that host only (not `host.evil.net`).
        static bool Allowed(string url, string prefix) =>
            prefix.Contains('/')
                ? url.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                : url.TrimEnd('/').Equals(prefix, StringComparison.OrdinalIgnoreCase);
    }

    private static string SourceFile([System.Runtime.CompilerServices.CallerFilePath] string path = "") => path;
}
