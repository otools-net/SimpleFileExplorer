using System.Net;
using System.Text.Json.Nodes;
using Otools.Net.Sfe.Core.Search;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Searching;

/// <summary>
/// A search too large to run answers 400 with its reason under <c>q</c> (audit B14). Every route that searches (the
/// library, tags, connections) parses with <see cref="SearchQuery.Parse"/>, which refuses it; <c>SearchProblems</c>
/// answers.
/// </summary>
[TestClass]
public sealed class SearchLimitRouteTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task ASearchOfTooManyTermsIsRefusedWithItsReason()
    {
        using var library = new TestLibrary();
        await using var factory = ApiClients.CreateFactory(library);
        using var admin = await ApiClients.SetUpAsync(factory, TestContext.CancellationToken);
        var terms = string.Join(' ', Enumerable.Range(0, SearchQuery.MaxTerms + 1).Select(i => $"w{i}"));

        using var answer = await admin.GetAsync(
            $"{V1}/search?q={Uri.EscapeDataString(terms)}",
            TestContext.CancellationToken
        );
        var body = await answer.Content.ReadAsStringAsync(TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.BadRequest, answer.StatusCode, body);
        StringAssert.Contains(
            JsonNode.Parse(body)!["errors"]!["q"]![0]!.GetValue<string>(),
            $"at most {SearchQuery.MaxTerms}"
        );
    }
}
