using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.Files.TrashBin;

namespace Otools.Net.Sfe.Tests.NetworkDrive;

/// <summary>
/// MKCOL, DELETE, MOVE and COPY through the network drive (agents/docs/features/webdav-server.md, §3): through the
/// web app's services, so a deleted item is in the trash and comes back with its tags, a renamed or moved file keeps
/// them, a replaced item goes to the trash, a save by rename keeps the file's tags, and the folder rules hold.
/// </summary>
[TestClass]
public sealed class DavChangeTests : DavWriteTestBase
{
    [TestMethod]
    public async Task AFolderIsMadeAndAnItemDeletedToTheTrashComesBackWithItsTags()
    {
        var world = await WorldAsync(Factory());
        var drive = Drive(world);
        var tag = await TagAsync(world, "ChildDir/AFile1.txt");

        using var made = await SendAsync(drive, "MKCOL", world.At("ChildDir/New"));
        using var deleted = await SendAsync(drive, "DELETE", world.At("ChildDir/AFile1.txt"));
        var trash = (await SpaceAsync(world)).GetRequiredService<TrashListing>();
        var entry = (await trash.ListAsync(null, null, _ => true, Token)).Items.Single();
        var restorer = (await SpaceAsync(world)).GetRequiredService<TrashRestorer>();
        await restorer.RestoreAsync(entry.Id, new FileActor(world.AdminId, "admin"), Token);

        Assert.AreEqual((HttpStatusCode.Created, HttpStatusCode.NoContent), (made.StatusCode, deleted.StatusCode));
        Assert.IsTrue(Directory.Exists(Library.FullPath("ChildDir/New")));
        Assert.AreEqual("ChildDir/AFile1.txt", entry.Path);
        CollectionAssert.AreEqual(new[] { tag }, await TagsOfAsync(world, "ChildDir/AFile1.txt"));
    }

    [TestMethod]
    public async Task AFolderIsDeletedWholeAndASpaceThatDeletesForGoodNeedsThatRight()
    {
        var world = await WorldAsync(Factory(s => s["Sfe:Files:DeletePermanently"] = "true"));
        var (user, secret, users) = await UserWithDriveAsync(world, "ann");
        await SetGroupRightsAsync(world.Admin, users, [.. users.Rights, "files.webdav", "files.delete"]);

        using var refused = await SendAsync(
            Drive(world.Factory, user.UserName, secret),
            "DELETE",
            world.At("ChildDir")
        );
        using var deleted = await SendAsync(Drive(world), "DELETE", world.At("ChildDir"), null, ("Depth", "infinity"));
        using var depth = await SendAsync(Drive(world), "DELETE", world.At("RepeatedDir"), null, ("Depth", "0"));

        Assert.AreEqual(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.AreEqual(HttpStatusCode.BadRequest, depth.StatusCode);
        Assert.IsFalse(Directory.Exists(Library.FullPath("ChildDir")));
        var trash = (await SpaceAsync(world)).GetRequiredService<TrashListing>();
        Assert.IsEmpty((await trash.ListAsync(null, null, _ => true, Token)).Items, "Deleted for good");
    }

    [TestMethod]
    public async Task ARenameAndAMoveKeepTheTagsAndACopyTakesThem()
    {
        var world = await WorldAsync(Factory());
        var drive = Drive(world);
        var tag = await TagAsync(world, "RFile1.txt");

        using var renamed = await TransferAsync(drive, world, "MOVE", "RFile1.txt", "Renamed.txt");
        using var moved = await TransferAsync(drive, world, "MOVE", "Renamed.txt", "ChildDir/Moved.txt");
        using var copied = await TransferAsync(drive, world, "COPY", "ChildDir/Moved.txt", "RepeatedDir/Copy.txt");
        using var folder = await TransferAsync(drive, world, "COPY", "ChildDir", "Copied", ("Depth", "infinity"));

        Assert.AreEqual(HttpStatusCode.Created, renamed.StatusCode, await renamed.Content.ReadAsStringAsync(Token));
        Assert.AreEqual(HttpStatusCode.Created, moved.StatusCode, await moved.Content.ReadAsStringAsync(Token));
        Assert.AreEqual(HttpStatusCode.Created, copied.StatusCode, await copied.Content.ReadAsStringAsync(Token));
        Assert.AreEqual(HttpStatusCode.Created, folder.StatusCode, await folder.Content.ReadAsStringAsync(Token));
        CollectionAssert.AreEqual(new[] { tag }, await TagsOfAsync(world, "ChildDir/Moved.txt"));
        CollectionAssert.AreEqual(new[] { tag }, await TagsOfAsync(world, "RepeatedDir/Copy.txt"));
        Assert.IsTrue(File.Exists(Library.FullPath("Copied/Moved.txt")));
        Assert.IsFalse(File.Exists(Library.FullPath("RFile1.txt")));
    }

    [TestMethod]
    public async Task AnItemReplacedGoesToTheTrashAndOverwriteFalseIsHeld()
    {
        var world = await WorldAsync(Factory());
        var drive = Drive(world);
        var replacedText = await File.ReadAllTextAsync(Library.FullPath("RFile2"), Token);

        using var kept = await TransferAsync(drive, world, "COPY", "RFile1.txt", "RFile2", ("Overwrite", "F"));
        using var replaced = await TransferAsync(drive, world, "MOVE", "RFile1.txt", "ChildDir/AFile1.txt");
        using var folder = await TransferAsync(drive, world, "COPY", "ChildDir", "RepeatedDir");

        Assert.AreEqual(HttpStatusCode.PreconditionFailed, kept.StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, replaced.StatusCode, await replaced.Content.ReadAsStringAsync(Token));
        Assert.AreEqual(HttpStatusCode.NoContent, folder.StatusCode, await folder.Content.ReadAsStringAsync(Token));
        Assert.AreEqual(replacedText, await File.ReadAllTextAsync(Library.FullPath("RFile2"), Token));
        var trash = (await SpaceAsync(world)).GetRequiredService<TrashListing>();
        var entries = (await trash.ListAsync(null, null, _ => true, Token)).Items.Select(e => e.Path).ToList();
        CollectionAssert.AreEquivalent(new[] { "ChildDir/AFile1.txt", "RepeatedDir" }, entries);
        CollectionAssert.AreEquivalent(
            Directory.GetFileSystemEntries(Library.FullPath("ChildDir")).Select(Path.GetFileName).ToArray(),
            Directory.GetFileSystemEntries(Library.FullPath("RepeatedDir")).Select(Path.GetFileName).ToArray()
        );
    }

    [TestMethod]
    public async Task ASaveByRenameKeepsTheFilesTagsAndMakesItsOldContentAVersion()
    {
        var world = await WorldAsync(Factory());
        var drive = Drive(world);
        var tag = await TagAsync(world, "ChildDir/AFile1.txt");
        await PutAsync(drive, world.At("ChildDir/.goutputstream-X1"), "saved by gedit", HttpStatusCode.Created);

        using var saved = await TransferAsync(
            drive,
            world,
            "MOVE",
            "ChildDir/.goutputstream-X1",
            "ChildDir/AFile1.txt"
        );

        Assert.AreEqual(HttpStatusCode.NoContent, saved.StatusCode, await saved.Content.ReadAsStringAsync(Token));
        Assert.AreEqual("saved by gedit", await File.ReadAllTextAsync(Library.FullPath("ChildDir/AFile1.txt"), Token));
        Assert.IsFalse(File.Exists(Library.FullPath("ChildDir/.goutputstream-X1")));
        CollectionAssert.AreEqual(new[] { tag }, await TagsOfAsync(world, "ChildDir/AFile1.txt"));
        Assert.HasCount(1, await VersionsAsync(world, "ChildDir/AFile1.txt"));
    }

    [TestMethod]
    public async Task FolderRulesHoldOnEveryWrite()
    {
        var world = await WorldAsync(Factory());
        var (user, secret, users) = await UserWithDriveAsync(world, "ann");
        string[] writes =
        [
            "files.upload",
            "files.createFolders",
            "files.rename",
            "files.move",
            "files.copy",
            "files.delete",
        ];
        await SetGroupRightsAsync(world.Admin, users, [.. users.Rights, "files.webdav", .. writes]);
        await SetRuleAsync(world.Admin, "ChildDir", users.Id, FolderLevel.Read);
        await SetRuleAsync(world.Admin, "SpecialDir", users.Id, FolderLevel.Hidden);
        var drive = Drive(world.Factory, user.UserName, secret);

        HttpStatusCode[] readOnly =
        [
            (await PutAsync(drive, world.At("ChildDir/a.txt"), "x", HttpStatusCode.Forbidden)).StatusCode,
            (await SendAsync(drive, "MKCOL", world.At("ChildDir/New"))).StatusCode,
            (await SendAsync(drive, "DELETE", world.At("ChildDir/AFile1.txt"))).StatusCode,
            (await TransferAsync(drive, world, "MOVE", "ChildDir/AFile1.txt", "Out.txt")).StatusCode,
            (await TransferAsync(drive, world, "COPY", "RFile2", "ChildDir/In.txt")).StatusCode,
            (await SendAsync(drive, "PROPPATCH", world.At("ChildDir/AFile1.txt"))).StatusCode,
        ];
        HttpStatusCode[] hidden =
        [
            (await SendAsync(drive, "DELETE", world.At("SpecialDir"))).StatusCode,
            (await PutAsync(drive, world.At("SpecialDir/a.txt"), "x", HttpStatusCode.Conflict)).StatusCode,
            (await TransferAsync(drive, world, "COPY", "RFile2", "SpecialDir/b.txt")).StatusCode,
        ];
        using var allowed = await TransferAsync(drive, world, "COPY", "ChildDir/AFile1.txt", "ann.txt");

        CollectionAssert.AreEqual(Enumerable.Repeat(HttpStatusCode.Forbidden, readOnly.Length).ToArray(), readOnly);
        CollectionAssert.AreEqual(
            new[] { HttpStatusCode.NotFound, HttpStatusCode.Conflict, HttpStatusCode.Conflict },
            hidden
        );
        Assert.AreEqual(HttpStatusCode.Created, allowed.StatusCode, await allowed.Content.ReadAsStringAsync(Token));
        Assert.IsTrue(File.Exists(Library.FullPath("ChildDir/AFile1.txt")));
    }

    [TestMethod]
    public async Task AFolderMovedWhereOthersSeeMoreIsMovedAndLogged()
    {
        var world = await WorldAsync(Factory());
        var (_, _, users) = await UserWithDriveAsync(world, "ann");
        await SetRuleAsync(world.Admin, "ChildDir", users.Id, FolderLevel.Hidden);
        await SetRuleAsync(world.Admin, "RepeatedDir", users.Id, FolderLevel.Write);
        Directory.CreateDirectory(Library.FullPath("ChildDir/Private"));

        using var moved = await TransferAsync(Drive(world), world, "MOVE", "ChildDir/Private", "RepeatedDir/Private");

        Assert.AreEqual(HttpStatusCode.Created, moved.StatusCode, await moved.Content.ReadAsStringAsync(Token));
        Assert.IsTrue(Directory.Exists(Library.FullPath("RepeatedDir/Private")));
        StringAssert.Contains(await LogTextAsync(world.Factory), "which gives more access to");
    }
}
