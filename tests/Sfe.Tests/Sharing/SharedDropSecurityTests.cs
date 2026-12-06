using System.Net;
using System.Text;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.Sharing;

/// <summary>
/// Links that receive files against their limits in time and rights (agents/docs/features/public-shares-security.md):
/// a link stops taking files as soon as its owner may no longer upload into its folder, its space turns links off, it
/// expires or ends; files being sent then stop too.
/// </summary>
[TestClass]
public sealed class SharedDropSecurityTests : SharedTestBase
{
    private static readonly byte[] Bytes = Encoding.UTF8.GetBytes("twelve bytes");

    [TestMethod]
    public async Task ALinkStopsTakingFilesWhileItsOwnerMayNoLongerUploadThere()
    {
        var factory = Factory();
        var (admin, _) = await AdminAsync(factory);
        var users = await GroupAsync(admin, BuiltInGroup.Users, Token);
        await CreateUserAsync(admin, "bob", [users.Id], Token);
        users = await GroupAsync(admin, BuiltInGroup.Users, Token);
        await SetRightsAsync(admin, users, [.. users.Rights, Rights.UploadFiles]);
        users = await GroupAsync(admin, BuiltInGroup.Users, Token);
        var bob = new ShareClient(Keep(await ApiClients.SignInAsync(factory, "bob", "bob-password", Token)), Token);
        var (made, guest) = await OpenedAsync(factory, bob, SharedDropTests.Drop("Media"));
        var pending = await guest.StartDropOkAsync(made.Id, "pending.bin", Bytes.Length);
        var count = 0;
        async Task<HttpStatusCode> SendAsync() => (await guest.SendAsync(made.Id, $"f{count++}.txt", Bytes)).Status;
        async Task<HttpStatusCode> StartAsync()
        {
            using var response = await guest.StartDropAsync(made.Id, "x.txt", 1);
            return response.StatusCode;
        }

        var before = await SendAsync();
        await SetRightsAsync(admin, users, [.. users.Rights.Where(r => r != Rights.UploadFiles)]);
        var rightLost = await StartAsync();
        using var chunkWithoutRight = await guest.ChunkAsync(made.Id, pending.Id, 0, Bytes);
        await SetRightsAsync(admin, users, users.Rights);
        var rightBack = await SendAsync();
        await SetRuleAsync(admin, "Media", users.Id, FolderLevel.Read);
        var readOnly = await StartAsync();
        using var summaryReadOnly = await guest.GetAsync(made.Id);
        await SetRuleAsync(admin, "Media", users.Id, null);
        var writable = await SendAsync();

        Assert.AreEqual(HttpStatusCode.NoContent, before);
        Assert.AreEqual(HttpStatusCode.NotFound, rightLost, "files.upload lost");
        Assert.AreEqual(HttpStatusCode.NotFound, chunkWithoutRight.StatusCode, "Files being sent stop too");
        Assert.AreEqual(HttpStatusCode.NoContent, rightBack);
        Assert.AreEqual(HttpStatusCode.NotFound, readOnly, "A folder rule leaving the folder read only");
        Assert.AreEqual(HttpStatusCode.NotFound, summaryReadOnly.StatusCode, "The page says the link is gone");
        Assert.AreEqual(HttpStatusCode.NoContent, writable);
    }

    [TestMethod]
    public async Task AnExpiredEndedOrTurnedOffLinkTakesNoMoreChunks()
    {
        var factory = Factory();
        var (admin, shares) = await AdminAsync(factory);
        var (made, guest) = await OpenedAsync(factory, shares, SharedDropTests.Drop("Media"));
        var upload = await guest.StartDropOkAsync(made.Id, "late.bin", Bytes.Length);

        await SetSharesAsync(admin, false);
        using var off = await guest.ChunkAsync(made.Id, upload.Id, 0, Bytes);
        await SetSharesAsync(admin, true);
        await UpdateRowAsync(factory, made.Id, row => row.Expires = DateTime.UtcNow.AddMinutes(-1));
        using var expired = await guest.ChunkAsync(made.Id, upload.Id, 0, Bytes);
        await UpdateRowAsync(factory, made.Id, row => row.Expires = null);
        using var working = await guest.ChunkAsync(made.Id, upload.Id, 0, Bytes);
        Assert.AreEqual(HttpStatusCode.NoContent, await shares.EndAsync(made.Id));
        using var ended = await guest.FinishDropAsync(made.Id, upload.Id);

        Assert.AreEqual(HttpStatusCode.NotFound, off.StatusCode, "Links turned off in the space");
        Assert.AreEqual(HttpStatusCode.NotFound, expired.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, working.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, ended.StatusCode);
        Assert.IsFalse(File.Exists(Library.FullPath("Media/late.bin")));
    }

    [TestMethod]
    public async Task TooManyFilesBeingSentAtOnceWait()
    {
        var factory = Factory();
        var (_, shares) = await AdminAsync(factory);
        var (made, guest) = await OpenedAsync(factory, shares, SharedDropTests.Drop("Media"));

        for (var i = 0; i < Api.Endpoints.Sharing.SharedDrops.MaxUnfinished; i++)
            await guest.StartDropOkAsync(made.Id, $"f{i}.bin", 1);
        using var oneMore = await guest.StartDropAsync(made.Id, "more.bin", 1);

        Assert.AreEqual(HttpStatusCode.TooManyRequests, oneMore.StatusCode);
    }
}
