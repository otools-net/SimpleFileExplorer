using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.AppSettings;
using Otools.Net.Sfe.Api.Endpoints.UserAccounts;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.AccessRights;

/// <summary>
/// The file management rights go to the built-in Administrators group (owner, 2026-12-07): in a new space, and once
/// in the spaces of an install updated from before revision 28. A right taken away afterwards is not given back. Runs
/// on SQLite and on PostgreSQL (the downgrade goes through EF).
/// </summary>
[TestClass]
public sealed class AdministratorFileRightTests
{
    private static readonly string[] FileRights =
    [
        Rights.CreateFolders,
        Rights.RenameFiles,
        Rights.DeleteFiles,
        Rights.DeletePermanently,
        Rights.MoveFiles,
        Rights.CopyFiles,
        Rights.UploadFiles,
        Rights.CreateFiles,
        Rights.ExtractFiles,
        Rights.CompressFiles,
    ];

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
    public void TheFileManagementRightsAreTheAdministratorsOnly()
    {
        var changesFiles = RightCatalog
            .TenantRights.Where(r => r.ChangesFiles && r.Area == "File management")
            .ToList();

        CollectionAssert.AreEquivalent(FileRights, changesFiles.Select(r => r.Id).ToList());
        foreach (var right in changesFiles)
        {
            CollectionAssert.AreEqual(new[] { BuiltInGroup.Administrators }, right.DefaultGroups.ToArray(), right.Id);
            Assert.AreEqual(28, right.Since, right.Id);
        }
    }

    [TestMethod]
    public async Task ASpaceAdministratorOfANewSpaceMayChangeFiles()
    {
        var factory = Keep(ApiClients.CreateFactory(_library));
        var admin = Keep(await ApiClients.SetUpAsync(factory, Token));
        var groups = await GetAsync<List<GroupInfo>>(admin, $"{V1}/access/groups", Token);
        var administrators = groups.Single(g => g.BuiltIn == BuiltInGroup.Administrators);
        using var created = await admin.PostAsJsonAsync(
            $"{V1}/access/users",
            new UserInput("carol", Password: "carol-password", GroupIds: [administrators.Id]),
            Token
        );
        Assert.AreEqual(HttpStatusCode.Created, created.StatusCode, await created.Content.ReadAsStringAsync(Token));
        var carol = Keep(await ApiClients.SignInAsync(factory, "carol", "carol-password", Token));

        var config = await GetAsync<ClientConfig>(carol, $"{V1}/config", Token);

        foreach (var right in FileRights)
        {
            Assert.Contains(right, administrators.Rights);
            Assert.DoesNotContain(right, groups.Single(g => g.BuiltIn == BuiltInGroup.Users).Rights);
            Assert.DoesNotContain(right, groups.Single(g => g.BuiltIn == BuiltInGroup.Guests).Rights);
            Assert.Contains(right, config.Rights);
        }
    }

    [TestMethod]
    public async Task AnUpdatedInstallGivesThemToItsAdministratorsOnce()
    {
        await using (var first = ApiClients.CreateFactory(_library))
        {
            (await ApiClients.SetUpAsync(first, Token)).Dispose();
            await DowngradeAsync(first);
        }

        await using (var updated = ApiClients.CreateFactory(_library))
        {
            await ApiClients.MigrateAsync(updated, Token);
            var groups = await GroupsAsync(updated);

            foreach (var right in FileRights)
            {
                Assert.Contains(right, groups[BuiltInGroup.Administrators], right);
                Assert.DoesNotContain(right, groups[BuiltInGroup.Guests], right);
            }
            Assert.DoesNotContain(Rights.RenameFiles, groups[BuiltInGroup.Users]);
            Assert.Contains(Rights.UploadFiles, groups[BuiltInGroup.Users], "Given by hand before: kept");
            await TakeAwayAsync(updated, Rights.DeletePermanently);
        }

        var restarted = Keep(ApiClients.CreateFactory(_library));
        var after = await GroupsAsync(restarted);

        Assert.DoesNotContain(Rights.DeletePermanently, after[BuiltInGroup.Administrators], "Taken away: not given back");
        Assert.Contains(Rights.UploadFiles, after[BuiltInGroup.Administrators]);
    }

    /// <summary>
    /// The accounts' database as an earlier version left it: no group has the file rights but the one an
    /// administrator gave the Users group, revision 27, an older version.
    /// </summary>
    private async Task DowngradeAsync(WebApplicationFactory<Program> factory)
    {
        await using var db = await DbAsync(factory);
        await db.GroupRights.Where(r => FileRights.Contains(r.Right)).ExecuteDeleteAsync(Token);
        var users = await db.Groups.SingleAsync(g => g.BuiltIn == BuiltInGroup.Users, Token);
        db.GroupRights.Add(new GroupRight { GroupId = users.Id, Right = Rights.UploadFiles });
        await db.Tenants.ExecuteUpdateAsync(s => s.SetProperty(t => t.RightsRevision, 27), Token);
        await db
            .ServerProperties.Where(p => p.Key == ServerProperty.VersionKey)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Value, "1.99.0"), Token);
        await db.SaveChangesAsync(Token);
    }

    private async Task TakeAwayAsync(WebApplicationFactory<Program> factory, string right)
    {
        await using var db = await DbAsync(factory);
        await db
            .GroupRights.Where(r => r.Right == right && r.Group!.BuiltIn == BuiltInGroup.Administrators)
            .ExecuteDeleteAsync(Token);
    }

    private async Task<Dictionary<BuiltInGroup, List<string>>> GroupsAsync(WebApplicationFactory<Program> factory)
    {
        var admin = Keep(await ApiClients.SignInAsync(factory, ApiClients.AdminName, ApiClients.AdminPassword, Token));
        var groups = await GetAsync<List<GroupInfo>>(admin, $"{V1}/access/groups", Token);
        return groups.Where(g => g.BuiltIn is not null).ToDictionary(g => g.BuiltIn!.Value, g => g.Rights.ToList());
    }

    private Task<AccessDbContext> DbAsync(WebApplicationFactory<Program> factory) =>
        factory.Services.GetRequiredService<IDbContextFactory<AccessDbContext>>().CreateDbContextAsync(Token);

    private T Keep<T>(T disposable)
        where T : IDisposable
    {
        _disposables.Add(disposable);
        return disposable;
    }
}
