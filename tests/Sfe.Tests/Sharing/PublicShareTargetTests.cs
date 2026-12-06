using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.Browsing;
using Otools.Net.Sfe.Api.Endpoints.FileManagement;
using Otools.Net.Sfe.Api.Endpoints.Sharing;
using Otools.Net.Sfe.Api.Security.PlayerLinks;
using Otools.Net.Sfe.Api.Tenancy;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Access.Sharing;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Tests.Infrastructure;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.Sharing;

/// <summary>
/// Public shares follow their targets (agents/docs/features/public-shares.md): a rename made in SFE takes their paths
/// along, a delete or a move to the trash ends them (a restore doesn't bring them back), a scan finding a folder gone
/// ends its shares, an item deleted leaves its share; and the update that brings the tables.
/// </summary>
[TestClass]
public sealed class PublicShareTargetTests
{
    private TestLibrary _library = null!;
    private readonly List<IDisposable> _disposables = [];

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize() => _library = new TestLibrary();

    [TestCleanup]
    public void Cleanup()
    {
        foreach (var disposable in Enumerable.Reverse(_disposables))
            disposable.Dispose();
        _library.Dispose();
    }

    [TestMethod]
    public async Task ARenameInSfeTakesTheSharesAndTheirItemsAlong()
    {
        var (admin, shares) = await SignInAsync(Factory());
        var folder = await shares.CreateAsync(new PublicShareInput { Path = "Media" });
        var file = await shares.CreateAsync(new PublicShareInput { Path = "Media/photo.jpg" });
        var items = await shares.CreateAsync(new PublicShareInput { Paths = ["Media/Episode 2.mkv", "RFile1.txt"] });
        var other = await shares.CreateAsync(new PublicShareInput { Path = "RepeatedDir" });

        await PostOkAsync(admin, $"{V1}/files/rename", new RenameRequest("Media", "Videos"));

        Assert.AreEqual("Videos", (await shares.GetAsync(folder.Id)).Share.Path);
        Assert.AreEqual("Videos/photo.jpg", (await shares.GetAsync(file.Id)).Share.Path);
        CollectionAssert.AreEqual(
            new[] { "Videos/Episode 2.mkv", "RFile1.txt" },
            (await shares.GetAsync(items.Id)).Items.ToList()
        );
        Assert.AreEqual("RepeatedDir", (await shares.GetAsync(other.Id)).Share.Path, "Not below the folder");
    }

    [TestMethod]
    public async Task ADeleteEndsTheSharesBelowItAndARestoreDoesntBringThemBack()
    {
        var (admin, shares) = await SignInAsync(Factory());
        var folder = await shares.CreateAsync(new PublicShareInput { Path = "ChildDir" });
        var file = await shares.CreateAsync(new PublicShareInput { Path = "ChildDir/AFile1.txt" });
        var items = await shares.CreateAsync(new PublicShareInput { Paths = ["RFile1.txt", "RFile2"] });
        var permanent = await shares.CreateAsync(new PublicShareInput { Path = "Media/photo.jpg" });

        var trashed = await DeleteAsync(admin, new DeleteRequest(["ChildDir"]));
        await DeleteAsync(admin, new DeleteRequest(["RFile1.txt"]));
        await DeleteAsync(admin, new DeleteRequest(["Media/photo.jpg"], Permanent: true));
        await PostOkAsync(admin, $"{V1}/files/trash/{trashed.Items[0].TrashId}/restore", new { });
        var afterItem = await shares.GetAsync(items.Id);
        await DeleteAsync(admin, new DeleteRequest(["RFile2"]));

        Assert.IsTrue(Directory.Exists(_library.FullPath("ChildDir")), "Restored");
        foreach (var gone in new[] { folder, file, permanent })
        {
            var share = (await shares.GetAsync(gone.Id)).Share;
            Assert.AreEqual(PublicShareStatus.Ended, share.Status, gone.Path);
            Assert.AreEqual(PublicShareEndReason.Deleted, share.EndReason, gone.Path);
        }
        Assert.AreEqual(PublicShareStatus.Working, afterItem.Share.Status, "One item left");
        CollectionAssert.AreEqual(new[] { "RFile2" }, afterItem.Items.ToList());
        Assert.AreEqual(PublicShareStatus.Ended, (await shares.GetAsync(items.Id)).Share.Status, "No item left");
    }

    [TestMethod]
    public async Task AScanFindingAFolderGoneEndsItsShares()
    {
        var factory = Factory();
        var (_, shares) = await SignInAsync(factory);
        await ScanAsync(factory);
        var folder = await shares.CreateAsync(new PublicShareInput { Path = "RepeatedDir/ChildDir" });
        var inside = await shares.CreateAsync(new PublicShareInput { Path = "RepeatedDir/ChildDir/AFile1.txt" });
        var kept = await shares.CreateAsync(new PublicShareInput { Path = "RepeatedDir/RDFile1.txt" });

        // Deleted outside SFE, then made again: an old link must never show the new folder.
        Directory.Delete(_library.FullPath("RepeatedDir/ChildDir"), recursive: true);
        await ScanAsync(factory);
        _library.AddFile("RepeatedDir/ChildDir/AFile1.txt", 10);

        Assert.AreEqual(PublicShareEndReason.Missing, (await shares.GetAsync(folder.Id)).Share.EndReason);
        Assert.AreEqual(PublicShareEndReason.Missing, (await shares.GetAsync(inside.Id)).Share.EndReason);
        Assert.AreEqual(PublicShareStatus.Working, (await shares.GetAsync(kept.Id)).Share.Status);
    }

    [TestMethod]
    public async Task ARequestFindingTheTargetGoneEndsTheShareOnce()
    {
        var factory = Factory();
        var (_, shares) = await SignInAsync(factory);
        var made = await shares.CreateAsync(new PublicShareInput { Path = "RFile1.txt" });
        var targets = factory.Services.GetRequiredService<PublicShareTargets>();

        var first = await targets.EndMissingAsync(made.Id, Token);
        var second = await targets.EndMissingAsync(made.Id, Token);

        Assert.IsTrue(first);
        Assert.IsFalse(second);
        Assert.AreEqual(PublicShareEndReason.Missing, (await shares.GetAsync(made.Id)).Share.EndReason);
    }

    /// <summary>
    /// An install of 2.0 has no tables of public shares and its groups lack the rights: the update adds the tables to
    /// the SQLite file and gives the rights to the built-in groups (never the Guests). External-player links keep
    /// working. The version stamp is set below the running one (this build is still 2.0.0), as an update needs.
    /// </summary>
    [TestMethod]
    public async Task AnUpdatedInstallGetsTheTablesAndTheRightsAndKeepsItsPlayerLinks()
    {
        TestLibrary.RequireSqlite();
        await using (var factory = ApiClients.CreateFactory(_library))
            await ApiClients.SetUpAsync(factory, Token);
        await DowngradeAsync();

        var updated = Factory();
        await ApiClients.MigrateAsync(updated, Token);
        var (admin, shares) = await SignInAsync(updated, setUp: false);
        var groups = await GetAsync<List<GroupInfo>>(admin, $"{V1}/access/groups", Token);
        var made = await shares.CreateAsync(new PublicShareInput { Path = "Media/Episode 2.mkv" });
        var player = await PlayerLinkStatusAsync(updated, admin);

        Assert.AreEqual(PublicShareStatus.Working, made.Status);
        Assert.AreEqual(HttpStatusCode.OK, player, "External-player links are untouched");
        foreach (var right in new[] { Rights.Share, Rights.ManageShares })
        {
            Assert.Contains(right, groups.Single(g => g.BuiltIn == BuiltInGroup.Administrators).Rights);
            Assert.DoesNotContain(right, groups.Single(g => g.BuiltIn == BuiltInGroup.Guests).Rights);
        }
        Assert.Contains(Rights.Share, groups.Single(g => g.BuiltIn == BuiltInGroup.Users).Rights);
        Assert.DoesNotContain(Rights.ManageShares, groups.Single(g => g.BuiltIn == BuiltInGroup.Users).Rights);
    }

    /// <summary>The access database put back as 2.0 left it: no tables of shares, rights of revision 20.</summary>
    private async Task DowngradeAsync()
    {
        await using var connection = new SqliteConnection(_library.ConnectionString);
        await connection.OpenAsync(Token);
        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            DROP TABLE "PublicShareItems";
            DROP TABLE "PublicShares";
            DELETE FROM "GroupRights" WHERE "Right" IN ('{Rights.Share}', '{Rights.ManageShares}');
            UPDATE "Tenants" SET "RightsRevision" = 20;
            UPDATE "{AccessDbContext.ServerPropertiesTable}" SET "Value" = '1.99.0'
            WHERE "Key" = '{ServerProperty.VersionKey}';
            PRAGMA wal_checkpoint(TRUNCATE);
            """;
        await command.ExecuteNonQueryAsync(Token);
    }

    private async Task<HttpStatusCode> PlayerLinkStatusAsync(WebApplicationFactory<Program> factory, HttpClient admin)
    {
        using var made = await admin.PostAsJsonAsync(
            $"{V1}/files/links",
            new FileLinkRequest("Media/Episode 2.mkv"),
            Token
        );
        Assert.AreEqual(HttpStatusCode.OK, made.StatusCode, await made.Content.ReadAsStringAsync(Token));
        var link = (await made.Content.ReadFromJsonAsync<FileLink>(Json, Token))!;
        using var player = ApiClients.Create(factory);
        using var answer = await player.GetAsync("/" + link.Url, Token);
        return answer.StatusCode;
    }

    private async Task<(HttpClient Admin, ShareClient Shares)> SignInAsync(
        WebApplicationFactory<Program> factory,
        bool setUp = true
    )
    {
        var admin = setUp
            ? await ApiClients.SetUpAsync(factory, Token)
            : await ApiClients.SignInAsync(factory, ApiClients.AdminName, ApiClients.AdminPassword, Token);
        _disposables.Add(admin);
        return (admin, new ShareClient(admin, Token));
    }

    private async Task<DeleteResults> DeleteAsync(HttpClient admin, DeleteRequest request)
    {
        using var response = await admin.PostAsJsonAsync($"{V1}/files/delete", request, Json, Token);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        var results = (await response.Content.ReadFromJsonAsync<DeleteResults>(Json, Token))!;
        Assert.IsTrue(
            results.Items.All(i => i.Status == Core.Files.FileChanges.FileOperationStatus.Done),
            Messages(results)
        );
        return results;

        static string Messages(DeleteResults results) => string.Join(", ", results.Items.Select(x => x.Message));
    }

    private async Task PostOkAsync(HttpClient client, string url, object body)
    {
        using var response = await client.PostAsJsonAsync(url, body, Json, Token);
        Assert.IsTrue(response.IsSuccessStatusCode, $"{url}: {await response.Content.ReadAsStringAsync(Token)}");
    }

    private async Task ScanAsync(WebApplicationFactory<Program> factory)
    {
        var accounts = factory.Services.GetRequiredService<AccessService>();
        var tenant = (await accounts.GetTenantsAsync(Token)).Single(t => t.IsDefault).Id;
        var host = (await factory.Services.GetRequiredService<TenantRegistry>().GetAsync(tenant, Token))!;
        var coordinator = host.Services.GetRequiredService<ScanCoordinator>();
        Assert.IsTrue(coordinator.TryStart(""));
        await coordinator.Completion!;
    }

    private WebApplicationFactory<Program> Factory()
    {
        var factory = ApiClients.CreateFactory(_library, settings => settings["Sfe:Shares:Enabled"] = "true");
        _disposables.Add(factory);
        return factory;
    }
}
