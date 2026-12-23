using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Otools.Net.Sfe.Api.Endpoints.Scanning;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Searching;

/// <summary>
/// <c>GET search/suggest</c> and <c>GET search/facets</c> through the API: their answers, and 404 for a folder the
/// caller doesn't see. What they find is <see cref="SearchSuggestionTests"/>'.
/// </summary>
[TestClass]
public sealed class SearchAidRouteTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task SuggestionsAndCountsAreAnsweredForAFolderSeen()
    {
        using var library = new TestLibrary();
        await using var factory = ApiClients.CreateFactory(library);
        using var admin = await ApiClients.SetUpAsync(factory, TestContext.CancellationToken);
        await ScanAsync(admin);

        var suggestions = await GetAsync(admin, $"{V1}/search/suggest?q=me");
        var values = await GetAsync(admin, $"{V1}/search/suggest?q={Uri.EscapeDataString("-type:v")}");
        var facets = await GetAsync(admin, $"{V1}/search/facets?q=e:mkv&path=Media");
        using var nowhere = await admin.GetAsync(
            $"{V1}/search/suggest?q=me&path=..%2Foutside",
            TestContext.CancellationToken
        );
        using var nowhereCounted = await admin.GetAsync(
            $"{V1}/search/facets?q=&path=..%2Foutside",
            TestContext.CancellationToken
        );

        var folder = suggestions.AsArray().Single(s => s!["kind"]!.GetValue<string>() == "folder")!;
        Assert.AreEqual("Media", folder["path"]!.GetValue<string>());
        Assert.AreEqual("-type:video", values[0]!["text"]!.GetValue<string>());
        Assert.AreEqual("value", values[0]!["kind"]!.GetValue<string>());
        Assert.AreEqual(2, facets["total"]!.GetValue<int>());
        Assert.AreEqual("type:video", facets["kinds"]![0]!["term"]!.GetValue<string>());
        Assert.AreEqual(2, facets["extensions"]![0]!["count"]!.GetValue<int>());
        Assert.IsFalse(facets["tooMany"]!.GetValue<bool>());
        Assert.AreEqual(HttpStatusCode.NotFound, nowhere.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, nowhereCounted.StatusCode);
    }

    private async Task ScanAsync(HttpClient admin)
    {
        using (
            var started = await admin.PostAsJsonAsync($"{V1}/scan", new ScanRequest(""), TestContext.CancellationToken)
        )
        {
            Assert.AreEqual(HttpStatusCode.Accepted, started.StatusCode);
        }

        for (var attempt = 0; attempt < 200; attempt++)
        {
            if ((await GetAsync(admin, $"{V1}/scan"))["state"]!.GetValue<string>() != "running")
                return;
            await Task.Delay(50, TestContext.CancellationToken);
        }
        throw new AssertFailedException("Scan did not finish in time.");
    }

    private async Task<JsonNode> GetAsync(HttpClient client, string url)
    {
        using var answer = await client.GetAsync(url, TestContext.CancellationToken);
        var body = await answer.Content.ReadAsStringAsync(TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, answer.StatusCode, body);
        return JsonNode.Parse(body)!;
    }
}
