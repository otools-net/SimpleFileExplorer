using System.Net;
using System.Net.Http.Json;
using System.Xml.Linq;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.FileManagement;
using Otools.Net.Sfe.Api.Endpoints.WebDav;
using Otools.Net.Sfe.Core.Access;

namespace Otools.Net.Sfe.Tests.NetworkDrive;

/// <summary>
/// The network drive's locks (RFC 4918 class 2; agents/docs/features/webdav-server.md, §4): taking, refreshing and
/// removing them, what they refuse and to whom, the <c>If</c> header on every write, lock-null names, depth infinity,
/// caps, and the web app that ignores them.
/// </summary>
[TestClass]
public sealed class DavLockTests : DavLockTestBase
{
    [TestMethod]
    public async Task OptionsAndPropfindSayLocksAreTaken()
    {
        var world = await WorldAsync(Factory());
        var drive = Drive(world);
        using var options = await SendAsync(drive, "OPTIONS", world.At());
        var token = await LockedAsync(drive, world.At("RFile1.txt"));

        var document = await MultiStatusAsync(drive, world.At(), "1");
        var locked = ResponseOf(document, "/RFile1.txt");
        var other = ResponseOf(document, "/RFile2");

        Assert.AreEqual("1, 2", options.Headers.GetValues("DAV").Single());
        StringAssert.Contains(string.Join(",", options.Content.Headers.Allow), "UNLOCK");
        Assert.HasCount(2, Found(locked, D + "supportedlock")!.Elements(D + "lockentry"));
        Assert.AreEqual(token, TokenIn(new XDocument(Found(locked, D + "lockdiscovery"))));
        Assert.AreEqual("tester", Found(locked, D + "lockdiscovery")!.Descendants(D + "owner").Single().Value);
        Assert.IsEmpty(Found(other, D + "lockdiscovery")!.Elements());
    }

    [TestMethod]
    public async Task ALockIsTakenRefreshedAndRemoved()
    {
        var world = await WorldAsync(Factory(s => s["Sfe:WebDav:LockMinutes"] = "10"));
        var drive = Drive(world);
        var url = world.At("RFile1.txt");
        var token = await LockedAsync(drive, url, null, ("Timeout", "Infinite, Second-4100000000"));

        using var refreshed = await SendAsync(drive, "LOCK", url, null, If(token), ("Timeout", "Second-30"));
        var refreshedText = await refreshed.Content.ReadAsStringAsync(Token);
        using var wrongRefresh = await SendAsync(drive, "LOCK", url, null, If("urn:uuid:unknown"));
        using var unlockedElsewhere = await UnlockAsync(drive, world.At("RFile2"), token);
        using var unlocked = await UnlockAsync(drive, url, token);
        using var again = await UnlockAsync(drive, url, token);
        using var put = await SendAsync(drive, "PUT", url, new StringContent("free"));

        Assert.AreEqual(HttpStatusCode.OK, refreshed.StatusCode, refreshedText);
        Assert.AreEqual("Second-30", XDocument.Parse(refreshedText).Descendants(D + "timeout").Single().Value);
        Assert.AreEqual(HttpStatusCode.PreconditionFailed, wrongRefresh.StatusCode);
        Assert.AreEqual(HttpStatusCode.Conflict, unlockedElsewhere.StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, unlocked.StatusCode);
        Assert.AreEqual(HttpStatusCode.Conflict, again.StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, put.StatusCode);
    }

    [TestMethod]
    public async Task TheTimeoutIsCappedBySetting()
    {
        var world = await WorldAsync(Factory(s => s["Sfe:WebDav:LockMinutes"] = "10"));
        var drive = Drive(world);

        using var response = await LockAsync(drive, world.At("RFile1.txt"), null, ("Timeout", "Infinite"));
        var document = XDocument.Parse(await response.Content.ReadAsStringAsync(Token));

        Assert.AreEqual("Second-600", document.Descendants(D + "timeout").Single().Value);
    }

    [TestMethod]
    public async Task ExclusiveAndSharedLocksConflictAsTheRfcSays()
    {
        var world = await WorldAsync(Factory());
        var drive = Drive(world);
        await LockedAsync(drive, world.At("RFile1.txt"), LockBody("shared"));
        await LockedAsync(drive, world.At("RFile1.txt"), LockBody("shared"));
        await LockedAsync(drive, world.At("RFile2"));

        using var exclusiveOverShared = await LockAsync(drive, world.At("RFile1.txt"));
        using var sharedOverExclusive = await LockAsync(drive, world.At("RFile2"), LockBody("shared"));
        using var folderOverLocked = await LockAsync(drive, world.At("ChildDir"));
        using var folderAlone = await LockAsync(drive, world.At("ChildDir"), null, ("Depth", "0"));
        var body = await exclusiveOverShared.Content.ReadAsStringAsync(Token);

        Assert.AreEqual(HttpStatusCode.Locked, exclusiveOverShared.StatusCode);
        StringAssert.Contains(body, "no-conflicting-lock");
        Assert.AreEqual(HttpStatusCode.Locked, sharedOverExclusive.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, folderOverLocked.StatusCode, "nothing below ChildDir is locked");
        Assert.AreEqual(HttpStatusCode.Locked, folderAlone.StatusCode, "ChildDir is locked whole now");
    }

    [TestMethod]
    public async Task WritesNeedTheTokenOfALock()
    {
        var world = await WorldAsync(Factory());
        var drive = Drive(world);
        var url = world.At("RFile1.txt");
        var token = await LockedAsync(drive, url);

        HttpStatusCode[] refused =
        [
            (await SendAsync(drive, "PUT", url, new StringContent("x"))).StatusCode,
            (await SendAsync(drive, "DELETE", url)).StatusCode,
            (await SendAsync(drive, "PROPPATCH", url)).StatusCode,
            (await TransferAsync(drive, world, "MOVE", "RFile1.txt", "Moved.txt")).StatusCode,
            (await TransferAsync(drive, world, "COPY", "RFile2", "RFile1.txt")).StatusCode,
        ];
        using var locked = await SendAsync(drive, "PUT", url, new StringContent("x"));
        var body = XDocument.Parse(await locked.Content.ReadAsStringAsync(Token));
        using var copied = await TransferAsync(drive, world, "COPY", "RFile1.txt", "Copy.txt");
        using var written = await SendAsync(drive, "PUT", url, new StringContent("mine"), If(token));
        using var tagged = await SendAsync(
            drive,
            "PUT",
            url,
            new StringContent("tagged"),
            ("If", $"<http://localhost{url}> (<{token}>)")
        );

        CollectionAssert.AreEqual(Enumerable.Repeat(HttpStatusCode.Locked, refused.Length).ToArray(), refused);
        Assert.AreEqual(url, body.Descendants(D + "lock-token-submitted").Single().Element(D + "href")!.Value);
        Assert.AreEqual(HttpStatusCode.Created, copied.StatusCode, "a copy's source needs no token");
        Assert.AreEqual(HttpStatusCode.NoContent, written.StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, tagged.StatusCode);
        Assert.AreEqual("tagged", await File.ReadAllTextAsync(Library.FullPath("RFile1.txt"), Token));
    }

    [TestMethod]
    public async Task IfWithETagsAndUnknownTokensIsChecked()
    {
        var world = await WorldAsync(Factory());
        var drive = Drive(world);
        var url = world.At("RFile1.txt");
        using var head = await SendAsync(drive, "HEAD", url);
        var etag = head.Headers.ETag!.Tag;

        using var stale = await SendAsync(drive, "PUT", url, new StringContent("x"), ("If", "([\"1-2\"])"));
        using var unknown = await SendAsync(drive, "PUT", url, new StringContent("x"), If("urn:uuid:none"));
        using var unreadable = await SendAsync(drive, "PUT", url, new StringContent("x"), ("If", "(<a> [x"));
        using var noLock = await SendAsync(drive, "PUT", url, new StringContent("x"), ("If", "(<DAV:no-lock>)"));
        using var either = await SendAsync(
            drive,
            "PUT",
            url,
            new StringContent("matched"),
            ("If", $"(<urn:uuid:none>) ([{etag}])")
        );
        using var notNoLock = await SendAsync(
            drive,
            "PUT",
            url,
            new StringContent("again"),
            ("If", "(Not <DAV:no-lock>)")
        );

        Assert.AreEqual(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.AreEqual(HttpStatusCode.PreconditionFailed, unknown.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, unreadable.StatusCode);
        Assert.AreEqual(HttpStatusCode.PreconditionFailed, noLock.StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, either.StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, notNoLock.StatusCode);
    }

    [TestMethod]
    public async Task ALockOfANameNotThereMakesAnEmptyFile()
    {
        var world = await WorldAsync(Factory());
        var drive = Drive(world);
        var url = world.At("ChildDir/Report.docx");

        using var made = await LockAsync(drive, url);
        var token = made.Headers.GetValues("Lock-Token").Single().Trim('<', '>');
        using var listed = await PropfindAsync(drive, url, "0");
        using var put = await SendAsync(drive, "PUT", url, new StringContent("content"), If(token));
        using var noFolder = await LockAsync(drive, world.At("Nowhere/Report.docx"));

        Assert.AreEqual(HttpStatusCode.Created, made.StatusCode);
        Assert.AreEqual((HttpStatusCode)207, listed.StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, put.StatusCode);
        Assert.AreEqual("content", await File.ReadAllTextAsync(Library.FullPath("ChildDir/Report.docx"), Token));
        Assert.AreEqual(HttpStatusCode.Conflict, noFolder.StatusCode);
    }

    [TestMethod]
    public async Task AFolderLockedWholeGuardsWhatIsBelow()
    {
        var world = await WorldAsync(Factory());
        var drive = Drive(world);
        var token = await LockedAsync(drive, world.At("ChildDir/"));

        using var inside = await SendAsync(drive, "PUT", world.At("ChildDir/AFile1.txt"), new StringContent("x"));
        using var added = await SendAsync(drive, "PUT", world.At("ChildDir/New.txt"), new StringContent("x"));
        using var movedIn = await TransferAsync(drive, world, "COPY", "RFile2", "ChildDir/RFile2");
        using var withToken = await SendAsync(
            drive,
            "PUT",
            world.At("ChildDir/New.txt"),
            new StringContent("x"),
            ("If", $"<{world.At("ChildDir/")}> (<{token}>)")
        );
        using var below = await LockAsync(drive, world.At("ChildDir/AFile2"));
        var discovery = await MultiStatusAsync(drive, world.At("ChildDir/AFile2"), "0");

        Assert.AreEqual(HttpStatusCode.Locked, inside.StatusCode);
        Assert.AreEqual(HttpStatusCode.Locked, added.StatusCode);
        Assert.AreEqual(HttpStatusCode.Locked, movedIn.StatusCode);
        Assert.AreEqual(HttpStatusCode.Created, withToken.StatusCode);
        Assert.AreEqual(HttpStatusCode.Locked, below.StatusCode);
        Assert.AreEqual(
            world.At("ChildDir/"),
            discovery.Descendants(D + "lockroot").Single().Element(D + "href")!.Value
        );
    }

    [TestMethod]
    public async Task AFolderWithALockBelowIsNotDeletedWithoutItsToken()
    {
        var world = await WorldAsync(Factory());
        var drive = Drive(world);
        var token = await LockedAsync(drive, world.At("ChildDir/AFile1.txt"));

        using var refused = await SendAsync(drive, "DELETE", world.At("ChildDir/"));
        using var moved = await TransferAsync(drive, world, "MOVE", "ChildDir", "Elsewhere");
        using var deleted = await SendAsync(
            drive,
            "DELETE",
            world.At("ChildDir/"),
            null,
            ("If", $"<{world.At("ChildDir/AFile1.txt")}> (<{token}>)")
        );
        var locks = world.Factory.Services.GetRequiredService<DavLocks>();

        Assert.AreEqual(HttpStatusCode.Locked, refused.StatusCode);
        Assert.AreEqual(HttpStatusCode.Locked, moved.StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.AreEqual(0, locks.CountIn(await DefaultSpaceIdAsync(world)), "a deleted item's locks go with it");
    }

    [TestMethod]
    public async Task AnotherAccountCanUseNeitherTheTokenNorUnlock()
    {
        var world = await WorldAsync(Factory());
        var (user, secret, users) = await UserWithDriveAsync(world, "ann");
        await SetGroupRightsAsync(world.Admin, users, [.. users.Rights, "files.webdav", "files.upload"]);
        var ann = Drive(world.Factory, user.UserName, secret);
        var admin = Drive(world);
        var url = world.At("RFile1.txt");
        var token = await LockedAsync(admin, url);

        using var put = await SendAsync(ann, "PUT", url, new StringContent("x"), If(token));
        using var unlock = await UnlockAsync(ann, url, token);
        using var lockToo = await LockAsync(ann, url);

        Assert.AreEqual(HttpStatusCode.Locked, put.StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, unlock.StatusCode);
        Assert.AreEqual(HttpStatusCode.Locked, lockToo.StatusCode);
        StringAssert.Contains(await LogTextAsync(world.Factory), "unlock refused");
    }

    [TestMethod]
    public async Task TheWebAppIgnoresWebDavLocks()
    {
        var world = await WorldAsync(Factory());
        var drive = Drive(world);
        await LockedAsync(drive, world.At("RFile1.txt"));

        using var renamed = await world.Admin.PostAsJsonAsync(
            $"{V1}/files/rename",
            new RenameRequest("RFile1.txt", "Renamed.txt"),
            Token
        );

        Assert.AreEqual(HttpStatusCode.OK, renamed.StatusCode, await renamed.Content.ReadAsStringAsync(Token));
        Assert.IsTrue(File.Exists(Library.FullPath("Renamed.txt")));
    }

    [TestMethod]
    public async Task LocksAreCappedPerAccount()
    {
        var world = await WorldAsync(Factory());
        world.Factory.Services.GetRequiredService<DavLocks>().Caps = new DavLockCaps(2, 10);
        var drive = Drive(world);
        await LockedAsync(drive, world.At("RFile1.txt"));
        await LockedAsync(drive, world.At("RFile2"));

        using var third = await LockAsync(drive, world.At("ChildDir/AFile1.txt"));

        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, third.StatusCode);
        StringAssert.Contains(await LogTextAsync(world.Factory), "holds as many locks as it may");
    }

    [TestMethod]
    public async Task AnExpiredLockFreesItsFile()
    {
        var world = await WorldAsync(Factory());
        var drive = Drive(world);
        await LockedAsync(drive, world.At("RFile1.txt"), null, ("Timeout", "Second-1"));
        await Task.Delay(1100, Token);

        using var put = await SendAsync(drive, "PUT", world.At("RFile1.txt"), new StringContent("x"));

        Assert.AreEqual(HttpStatusCode.NoContent, put.StatusCode);
    }

    [TestMethod]
    public async Task LockRequestsAreCheckedBeforeAnything()
    {
        var world = await WorldAsync(Factory());
        var drive = Drive(world);
        var deep = string.Concat(Enumerable.Repeat("<D:x>", 40)) + string.Concat(Enumerable.Repeat("</D:x>", 40));

        HttpStatusCode[] statuses =
        [
            (await LockAsync(drive, world.At("RFile1.txt"), "<not xml")).StatusCode,
            (await LockAsync(drive, world.At("RFile1.txt"), LockBody(owner: deep))).StatusCode,
            (await LockAsync(drive, world.At("RFile1.txt"), new string(' ', 20_000) + LockBody())).StatusCode,
            (await LockAsync(drive, world.At("RFile1.txt"), null, ("Depth", "1"))).StatusCode,
            (await LockAsync(drive, world.At())).StatusCode,
            (await UnlockAsync(drive, world.At("RFile1.txt"), "urn:uuid:none")).StatusCode,
            (await SendAsync(drive, "UNLOCK", world.At("RFile1.txt"))).StatusCode,
            (await SendAsync(drive, "LOCK", world.At("RFile1.txt"))).StatusCode,
        ];

        CollectionAssert.AreEqual(
            new[]
            {
                HttpStatusCode.BadRequest,
                HttpStatusCode.BadRequest,
                HttpStatusCode.RequestEntityTooLarge,
                HttpStatusCode.BadRequest,
                HttpStatusCode.Forbidden,
                HttpStatusCode.Conflict,
                HttpStatusCode.BadRequest,
                HttpStatusCode.BadRequest,
            },
            statuses
        );
    }

    [TestMethod]
    public async Task AReadOnlyAccountCannotLock()
    {
        var world = await WorldAsync(Factory());
        var (user, secret, users) = await UserWithDriveAsync(world, "ann");
        await SetGroupRightsAsync(
            world.Admin,
            users,
            [.. users.Rights.Where(r => r != "files.upload"), "files.webdav"]
        );
        var ann = Drive(world.Factory, user.UserName, secret);

        using var response = await LockAsync(ann, world.At("RFile1.txt"));

        Assert.AreEqual(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private async Task<int> DefaultSpaceIdAsync(DavWorld world)
    {
        var accounts = world.Factory.Services.GetRequiredService<AccessService>();
        return (await accounts.GetTenantsAsync(Token)).Single(t => t.IsDefault).Id;
    }
}
