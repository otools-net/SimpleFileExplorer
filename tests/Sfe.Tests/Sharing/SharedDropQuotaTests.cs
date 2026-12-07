using System.Net;
using System.Net.Http.Json;
using Otools.Net.Sfe.Api.Endpoints.MyAccount;
using Otools.Net.Sfe.Api.Endpoints.Sessions;
using Otools.Net.Sfe.Api.Endpoints.UserAccounts;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.Sharing;

/// <summary>
/// A drop link into a home folder with a storage limit (agents/docs/features/quotas.md): what guests send counts
/// against that folder's limit, and a guest told there is no room learns neither the folder nor the limit.
/// </summary>
[TestClass]
public sealed class SharedDropQuotaTests : SharedTestBase
{
    [TestMethod]
    public async Task AGuestsFileCountsAgainstTheHomeFolderItLandsIn()
    {
        var factory = Factory();
        var (admin, shares) = await AdminAsync(factory);
        var session = await GetAsync<SessionInfo>(admin, $"{V1}/session", Token);
        using (var home = await admin.PutAsJsonAsync($"{V1}/me/home-folder", new HomeFolderInput("Media"), Json, Token))
            Assert.AreEqual(HttpStatusCode.OK, home.StatusCode);
        using (
            var limit = await admin.PutAsJsonAsync(
                $"{V1}/access/quotas/{session.User!.Id}",
                new QuotaLimitInput(1),
                Json,
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.OK, limit.StatusCode);
        }
        var (made, guest) = await OpenedAsync(factory, shares, SharedDropTests.Drop("Media", limit: 10L << 20));

        var fits = await guest.SendAsync(made.Id, "small.bin", new byte[300_000]);
        using var refused = await guest.StartDropAsync(made.Id, "big.bin", 900_000);
        var text = await guest.TextAsync(refused);

        Assert.AreEqual(HttpStatusCode.NoContent, fits.Status, fits.Body);
        Assert.AreEqual((HttpStatusCode)507, refused.StatusCode, text);
        Assert.DoesNotContain("Media", text);
        Assert.DoesNotContain("limit", text);
    }
}
