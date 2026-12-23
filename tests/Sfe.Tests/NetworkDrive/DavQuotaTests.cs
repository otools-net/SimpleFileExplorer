using System.Net;
using System.Net.Http.Json;
using Otools.Net.Sfe.Api.Endpoints.MyAccount;
using Otools.Net.Sfe.Api.Endpoints.UserAccounts;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.NetworkDrive;

/// <summary>
/// The network drive in a home folder with a storage limit (agents/docs/features/quotas.md): a PUT that doesn't fit
/// answers 507 and leaves nothing, and the quota properties tell the room the limit leaves.
/// </summary>
[TestClass]
public sealed class DavQuotaTests : DavWriteTestBase
{
    private const long Megabyte = 1024 * 1024;

    private const string QuotaProperties = """
        <d:propfind xmlns:d="DAV:"><d:prop><d:quota-available-bytes/><d:quota-used-bytes/></d:prop></d:propfind>
        """;

    [TestMethod]
    public async Task APutPastTheLimitAnswers507AndTheQuotaPropertiesTellTheRoom()
    {
        var world = await WorldAsync(Factory());
        await LimitedHomeAsync(world, "ChildDir", 1);
        var drive = Drive(world);

        await PutAsync(
            drive,
            world.At("ChildDir/too-big.bin"),
            new string('x', (int)(2 * Megabyte)),
            (HttpStatusCode)507
        );
        await PutAsync(
            drive,
            world.At("ChildDir/half.bin"),
            new string('x', (int)(Megabyte / 2)),
            HttpStatusCode.Created
        );
        await PutAsync(
            drive,
            world.At("ChildDir/more.bin"),
            new string('x', (int)(Megabyte * 6 / 10)),
            (HttpStatusCode)507
        );
        var asked = await MultiStatusAsync(drive, world.At("ChildDir/"), "0", QuotaProperties);

        Assert.IsFalse(File.Exists(Library.FullPath("ChildDir/too-big.bin")));
        Assert.IsFalse(File.Exists(Library.FullPath("ChildDir/more.bin")));
        Assert.IsEmpty(Directory.GetFiles(Library.FullPath("ChildDir"), "*.sfe-partial"));
        var folder = ResponseOf(asked, "ChildDir/");
        Assert.AreEqual((Megabyte / 2).ToString(), Found(folder, D + "quota-used-bytes")!.Value);
        Assert.AreEqual((Megabyte / 2).ToString(), Found(folder, D + "quota-available-bytes")!.Value);
    }

    [TestMethod]
    public async Task AFileWrittenOverCountsOnlyWhatItAdds()
    {
        var world = await WorldAsync(Factory());
        await LimitedHomeAsync(world, "ChildDir", 1);
        var drive = Drive(world);
        await PutAsync(
            drive,
            world.At("ChildDir/doc.bin"),
            new string('x', (int)(Megabyte * 8 / 10)),
            HttpStatusCode.Created
        );

        await PutAsync(
            drive,
            world.At("ChildDir/doc.bin"),
            new string('y', (int)(Megabyte * 9 / 10)),
            HttpStatusCode.NoContent
        );

        Assert.AreEqual(Megabyte * 9 / 10, new FileInfo(Library.FullPath("ChildDir/doc.bin")).Length);
    }

    /// <summary>
    /// The administrator's home folder made <paramref name="folder"/>, limited to <paramref name="megabytes"/>.
    /// </summary>
    private async Task LimitedHomeAsync(DavWorld world, string folder, long megabytes)
    {
        using (
            var home = await world.Admin.PutAsJsonAsync(
                $"{V1}/me/home-folder",
                new HomeFolderInput(folder),
                Json,
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.OK, home.StatusCode);
        }

        using var limit = await world.Admin.PutAsJsonAsync(
            $"{V1}/access/quotas/{world.AdminId}",
            new QuotaLimitInput(megabytes),
            Json,
            Token
        );
        Assert.AreEqual(HttpStatusCode.OK, limit.StatusCode, await limit.Content.ReadAsStringAsync(Token));
    }
}
