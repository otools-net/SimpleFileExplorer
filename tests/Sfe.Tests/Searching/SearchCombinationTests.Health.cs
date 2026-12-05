namespace Otools.Net.Sfe.Tests.Searching;

/// <summary>
/// The library's health (<c>health:</c>): unreadable media, content that isn't what its extension says; negatable and
/// combined like any filter. Temporary files by their names: <see cref="Scanning.HealthFlagTests"/>.
/// </summary>
public sealed partial class SearchCombinationTests
{
    [TestMethod]
    [DataRow("health:broken", Episode10)]
    [DataRow("HEALTH:Broken", Episode10)]
    [DataRow("health:badext", MediaFiles)]
    [DataRow("health:badext -health:broken", Photo + "|" + Holiday + "|" + Episode2)]
    [DataRow("health:badext e:mkv, health:broken", Episode2 + "|" + Episode10)]
    [DataRow("health:temp", "")]
    [DataRow("health:name", "")]
    public Task FindsTheLibrarysHealthTerms(string query, string expected) => AssertFindsAsync(query, expected);

    [TestMethod]
    public async Task MalformedHealthTermsAreIgnored()
    {
        var all = await SearchPathsAsync("s:>=0b");

        CollectionAssert.AreEquivalent(all, await SearchPathsAsync("health:good"), "Ignored, not searched as a word");
        CollectionAssert.AreEquivalent(all, await SearchPathsAsync("-health:"), "Ignored, not searched as a word");
    }
}
