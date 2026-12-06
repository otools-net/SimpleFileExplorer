using System.Net.Http.Json;
using System.Text.Json.Nodes;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.Sharing;

/// <summary>
/// The exposure check names the spaces whose public links are on, and warns while https isn't required
/// (agents/docs/features/public-shares.md, §7).
/// </summary>
[TestClass]
public sealed class ShareExposureTests : SharedTestBase
{
    [TestMethod]
    public async Task TheExposureCheckNamesTheSpacesWithPublicLinksOn()
    {
        var (admin, _) = await AdminAsync(Factory());

        var on = await ItemsAsync(admin);
        await SetSharesAsync(admin, false);
        var off = await ItemsAsync(admin);

        var shares = on.Single(item => item!["id"]!.GetValue<string>() == "shares-on")!;
        Assert.IsFalse(string.IsNullOrEmpty(shares["detail"]!.GetValue<string>()), "The space's name is the detail.");
        Assert.AreEqual("Sfe:Shares:Enabled", shares["setting"]!.GetValue<string>());
        var warning = on.Single(item => item!["id"]!.GetValue<string>() == "shares-without-https")!;
        Assert.AreEqual("warning", warning["level"]!.GetValue<string>());
        Assert.IsFalse(
            off.Any(item => item!["id"]!.GetValue<string>().StartsWith("shares-", StringComparison.Ordinal))
        );
    }

    private async Task<JsonArray> ItemsAsync(HttpClient admin)
    {
        var report = await admin.GetFromJsonAsync<JsonObject>($"{V1}/system/exposure", Token);
        return report!["items"]!.AsArray();
    }
}
