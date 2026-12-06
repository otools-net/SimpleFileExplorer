using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.AppSettings;
using Otools.Net.Sfe.Api.Endpoints.Sharing;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Access.Sharing;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Tests.Infrastructure;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.Sharing;

/// <summary>
/// The owner's and the administrators' routes of public shares (agents/docs/features/public-shares.md, step A1.1):
/// made, listed, changed and ended; the space's rules; nothing made while shares are off; search shares frozen and
/// capped; administrators listing and ending them, and "Revoke the links it gave" ending them too.
/// </summary>
[TestClass]
public sealed class PublicShareRouteTests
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
    public async Task AnOwnerMakesListsChangesAndEndsAShare()
    {
        var shares = await AdminSharesAsync(SharesOn());

        var made = await shares.CreateAsync(new PublicShareInput { Path = "Media/photo.jpg", Label = " Holiday " });
        var listed = await shares.ListAsync();
        var (changedStatus, changedBody) = await shares.ChangeAsync(
            made.Id,
            new PublicShareUpdate
            {
                Password = "blue-river-7",
                NewAddress = true,
                AllowDownload = false,
            }
        );
        var changed = await shares.GetAsync(made.Id);
        var ended = await shares.EndAsync(made.Id);
        var endedAgain = await shares.EndAsync(made.Id);
        var (lateChange, _) = await shares.ChangeAsync(made.Id, new PublicShareUpdate { Label = "x" });
        var afterEnd = (await shares.ListAsync()).Shares.Single();

        Assert.AreEqual(PublicShareKind.File, made.Kind);
        Assert.AreEqual("Holiday", made.Label);
        Assert.AreEqual(PublicShareStatus.Working, made.Status);
        Assert.IsTrue(PublicShareToken.TryParse(TokenOf(made), out _, out _), made.Link);
        Assert.AreEqual(made.Id, listed.Shares.Single().Id);
        Assert.AreEqual(made.Link, listed.Shares.Single().Link, "The owner copies the link again");
        Assert.AreEqual(HttpStatusCode.OK, changedStatus, changedBody);
        Assert.IsTrue(changed.Share.HasPassword);
        Assert.IsFalse(changed.Share.AllowDownload);
        Assert.AreNotEqual(made.Link, changed.Share.Link, "A new address");
        Assert.AreEqual(HttpStatusCode.NoContent, ended);
        Assert.AreEqual(HttpStatusCode.NotFound, endedAgain);
        Assert.AreEqual(HttpStatusCode.NotFound, lateChange);
        Assert.AreEqual(PublicShareStatus.Ended, afterEnd.Status);
        Assert.AreEqual(PublicShareEndReason.Revoked, afterEnd.EndReason);
        Assert.IsNull(afterEnd.Link);
    }

    [TestMethod]
    public async Task OnlyTheSecretsHashAndItsProtectedCopyAreKept()
    {
        var factory = Factory(SharesOn());
        var shares = await AdminSharesAsync(factory);

        var made = await shares.CreateAsync(new PublicShareInput { Path = "Media" });
        PublicShareToken.TryParse(TokenOf(made), out var lookup, out var hash);
        await using var db = await factory
            .Services.GetRequiredService<Microsoft.EntityFrameworkCore.IDbContextFactory<AccessDbContext>>()
            .CreateDbContextAsync(Token);
        var row = db.PublicShares.Single();

        Assert.AreEqual(PublicShareKind.Folder, made.Kind);
        Assert.AreEqual(43, TokenOf(made).Length);
        Assert.AreEqual(lookup, row.Lookup);
        Assert.IsTrue(PublicShareToken.Matches(hash, row.SecretHash));
        Assert.DoesNotContain(TokenOf(made)[11..], row.SecretProtected!, "The secret is never stored as it is");
    }

    [TestMethod]
    public async Task NothingIsMadeOrChangedWhileTheSpacesSharesAreOff()
    {
        var factory = Factory();
        var admin = Keep(await ApiClients.SetUpAsync(factory, Token));
        var shares = new ShareClient(admin, Token);

        var (offByDefault, problem) = await shares.TryCreateAsync(new PublicShareInput { Path = "RFile1.txt" });
        await SetSharesAsync(admin, true);
        var made = await shares.CreateAsync(new PublicShareInput { Path = "RFile1.txt" });
        await SetSharesAsync(admin, false);
        var (changed, _) = await shares.ChangeAsync(made.Id, new PublicShareUpdate { Label = "x" });
        var listed = await shares.ListAsync();
        var ended = await shares.EndAsync(made.Id);

        Assert.AreEqual(HttpStatusCode.Conflict, offByDefault);
        StringAssert.Contains(problem, "shares-off");
        Assert.AreEqual(HttpStatusCode.Conflict, changed);
        Assert.HasCount(1, listed.Shares, "Listing works while shares are off");
        Assert.AreEqual(HttpStatusCode.NoContent, ended, "Ending too");
    }

    [TestMethod]
    public async Task TheSpacesRulesApplyWhenAShareIsMadeOrChanged()
    {
        var shares = await AdminSharesAsync(
            SharesOn(settings =>
            {
                settings["Sfe:Shares:MaxDays"] = "7";
                settings["Sfe:Shares:RequirePassword"] = "true";
            })
        );
        var inThreeDays = DateTime.UtcNow.AddDays(3);

        var noPassword = await shares.TryCreateAsync(
            new PublicShareInput { Path = "RFile1.txt", Expires = inThreeDays }
        );
        var weak = await shares.TryCreateAsync(Good() with { Password = "password" });
        var never = await shares.TryCreateAsync(Good() with { Expires = null });
        var tooLate = await shares.TryCreateAsync(Good() with { Expires = DateTime.UtcNow.AddDays(30) });
        var past = await shares.TryCreateAsync(Good() with { Expires = DateTime.UtcNow.AddDays(-1) });
        var zeroLimit = await shares.TryCreateAsync(Good() with { DownloadLimit = 0 });
        var made = await shares.CreateAsync(Good() with { DownloadLimit = 3 });
        var (removePassword, _) = await shares.ChangeAsync(made.Id, new PublicShareUpdate { RemovePassword = true });
        var (noExpiry, _) = await shares.ChangeAsync(made.Id, new PublicShareUpdate { NoExpiry = true });

        Assert.AreEqual(HttpStatusCode.BadRequest, noPassword.Status);
        StringAssert.Contains(noPassword.Body, "requires a password");
        Assert.AreEqual(HttpStatusCode.BadRequest, weak.Status, "A common password");
        Assert.AreEqual(HttpStatusCode.BadRequest, never.Status);
        Assert.AreEqual(HttpStatusCode.BadRequest, tooLate.Status);
        Assert.AreEqual(HttpStatusCode.BadRequest, past.Status);
        Assert.AreEqual(HttpStatusCode.BadRequest, zeroLimit.Status);
        Assert.AreEqual(3, made.DownloadLimit);
        Assert.IsTrue(made.HasPassword);
        Assert.AreEqual(HttpStatusCode.BadRequest, removePassword);
        Assert.AreEqual(HttpStatusCode.BadRequest, noExpiry);

        PublicShareInput Good() =>
            new()
            {
                Path = "RFile1.txt",
                Expires = inThreeDays,
                Password = "blue-river-7",
            };
    }

    [TestMethod]
    public async Task OnlyWhatTheOwnerMayViewAndShareIsShared()
    {
        var shares = await AdminSharesAsync(SharesOn());

        var missing = await shares.TryCreateAsync(new PublicShareInput { Path = "Nowhere.txt" });
        var root = await shares.TryCreateAsync(new PublicShareInput { Path = "" });
        var outside = await shares.TryCreateAsync(new PublicShareInput { Path = "../outside.txt" });
        var workFolder = await shares.TryCreateAsync(new PublicShareInput { Path = ".sfe" });
        var twoTargets = await shares.TryCreateAsync(new PublicShareInput { Path = "RFile1.txt", Paths = ["RFile2"] });
        var none = await shares.TryCreateAsync(new PublicShareInput());
        var oneMissing = await shares.TryCreateAsync(new PublicShareInput { Paths = ["RFile1.txt", "Nowhere"] });

        Assert.AreEqual(HttpStatusCode.NotFound, missing.Status);
        Assert.AreEqual(HttpStatusCode.NotFound, root.Status, "Not the whole library");
        Assert.AreEqual(HttpStatusCode.NotFound, outside.Status);
        Assert.AreEqual(HttpStatusCode.NotFound, workFolder.Status);
        Assert.AreEqual(HttpStatusCode.BadRequest, twoTargets.Status);
        Assert.AreEqual(HttpStatusCode.BadRequest, none.Status);
        Assert.AreEqual(HttpStatusCode.NotFound, oneMissing.Status);
    }

    [TestMethod]
    public async Task ItemsAreCappedAndASearchIsFrozenIntoItems()
    {
        var factory = Factory(SharesOn(settings => settings["Sfe:Shares:MaxItems"] = "3"));
        var shares = await AdminSharesAsync(factory);
        await ScanAsync(factory);

        var items = await shares.CreateAsync(
            new PublicShareInput { Paths = ["Media/photo.jpg", "ChildDir", "Media/photo.jpg"] }
        );
        var tooMany = await shares.TryCreateAsync(
            new PublicShareInput { Paths = ["RFile1.txt", "RFile2", "ChildDir", "Media"] }
        );
        var searched = await shares.CreateAsync(new PublicShareInput { Query = "Episode", Folder = "Media" });
        var searchTooBig = await shares.TryCreateAsync(new PublicShareInput { Query = "" });
        _library.AddFile("Media/Episode 3.mkv", 10);
        await ScanAsync(factory);
        var later = await shares.GetAsync(searched.Id);

        Assert.AreEqual(PublicShareKind.Items, items.Kind);
        Assert.AreEqual(2, items.ItemCount, "The same path counts once");
        CollectionAssert.AreEqual(
            new[] { "Media/photo.jpg", "ChildDir" },
            (await shares.GetAsync(items.Id)).Items.ToList()
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, tooMany.Status);
        Assert.AreEqual(HttpStatusCode.BadRequest, searchTooBig.Status);
        Assert.AreEqual(2, searched.ItemCount);
        Assert.HasCount(2, later.Items, "A file found later is not added");
        Assert.DoesNotContain("Media/Episode 3.mkv", later.Items.ToList());
    }

    [TestMethod]
    public async Task MembersShareByDefaultAndAdministratorsListAndEndTheirShares()
    {
        var factory = Factory(SharesOn());
        var admin = Keep(await ApiClients.SetUpAsync(factory, Token));
        var users = (await GroupAsync(admin, BuiltInGroup.Users, Token)).Id;
        var sam = await CreateUserAsync(admin, "sam", [users], Token);
        var samsShares = new ShareClient(
            Keep(await ApiClients.SignInAsync(factory, "sam", "sam-password", Token)),
            Token
        );
        var first = await samsShares.CreateAsync(new PublicShareInput { Path = "Media/photo.jpg" });
        var second = await samsShares.CreateAsync(new PublicShareInput { Path = "RFile1.txt" });

        var seen = await GetAsync<PublicSharePage>(admin, $"{V1}/access/shares", Token);
        using var ended = await admin.DeleteAsync($"{V1}/access/shares/{first.Id}", Token);
        using var revokedAll = await admin.DeleteAsync($"{V1}/access/users/{sam.Id}/share-links", Token);
        var samSees = await samsShares.ListAsync();

        Assert.HasCount(2, seen.Shares);
        Assert.IsTrue(seen.Shares.All(s => s.Link is null && s.Owner == "sam"), "No link for administrators");
        Assert.AreEqual(HttpStatusCode.NoContent, ended.StatusCode);
        Assert.AreEqual(1, await revokedAll.Content.ReadFromJsonAsync<int>(Token), "The second share");
        Assert.IsTrue(samSees.Shares.All(s => s.Status == PublicShareStatus.Ended));
        Assert.AreEqual(second.Id, samSees.Shares[0].Id, "Newest first");
    }

    [TestMethod]
    public void TheRightsAreNeverGuestsAndShareAtAReadableFolder()
    {
        var share = RightCatalog.Find(Rights.Share)!;
        var manage = RightCatalog.Find(Rights.ManageShares)!;

        Assert.IsFalse(share.GuestAllowed);
        Assert.IsFalse(manage.GuestAllowed);
        CollectionAssert.AreEquivalent(
            new[] { BuiltInGroup.Administrators, BuiltInGroup.Users },
            share.DefaultGroups.ToList()
        );
        CollectionAssert.AreEquivalent(new[] { BuiltInGroup.Administrators }, manage.DefaultGroups.ToList());
        Assert.AreEqual(RightKind.Write, share.Kind);
        Assert.AreEqual(Otools.Net.Sfe.Core.Access.FolderPolicies.FolderLevel.Read, share.AtFolder);
    }

    [TestMethod]
    public async Task ARowEndedOrExpiredForThirtyDaysIsSwept()
    {
        var factory = Factory(SharesOn());
        var shares = await AdminSharesAsync(factory);
        var old = await shares.CreateAsync(new PublicShareInput { Path = "RFile1.txt" });
        var recent = await shares.CreateAsync(new PublicShareInput { Path = "RFile2" });
        var kept = await shares.CreateAsync(new PublicShareInput { Path = "Media" });
        await using (var db = await AccessDbAsync(factory))
        {
            var rows = db.PublicShares.ToDictionary(s => s.Id);
            rows[old.Id].Ended = DateTime.UtcNow.AddDays(-31);
            rows[recent.Id].Expires = DateTime.UtcNow.AddDays(-2);
            await db.SaveChangesAsync(Token);
        }

        var swept = await factory.Services.GetRequiredService<PublicShareStore>().SweepAsync(Token);

        Assert.AreEqual(1, swept);
        CollectionAssert.AreEquivalent(
            new[] { recent.Id, kept.Id },
            (await shares.ListAsync()).Shares.Select(s => s.Id).ToList()
        );
    }

    [TestMethod]
    public async Task TheConfigTellsTheShareDialogWhatTheSpaceAllows()
    {
        var factory = Factory();
        var admin = Keep(await ApiClients.SetUpAsync(factory, Token));
        var guests = (await GroupAsync(admin, BuiltInGroup.Guests, Token)).Id;
        await CreateUserAsync(admin, "gus", [guests], Token);
        var gus = Keep(await ApiClients.SignInAsync(factory, "gus", "gus-password", Token));

        var off = (await ConfigAsync(admin)).Shares;
        await SetSharesAsync(admin, true, maxDays: 14);
        var on = (await ConfigAsync(admin)).Shares;
        var guest = (await ConfigAsync(gus)).Shares;

        Assert.AreEqual(new SharesConfig(false, 0, false, 1000, 10240), off, "Off by default");
        Assert.AreEqual(new SharesConfig(true, 14, false, 1000, 10240), on);
        Assert.IsNull(guest, "Neither files.share nor shares.manage");
    }

    private Task<ClientConfig> ConfigAsync(HttpClient client) => GetAsync<ClientConfig>(client, $"{V1}/config", Token);

    /// <summary>Turns the space's public shares on or off, as its administrator does on its settings page.</summary>
    private async Task SetSharesAsync(HttpClient admin, bool enabled, int maxDays = 0)
    {
        var values = new Dictionary<string, System.Text.Json.Nodes.JsonNode?>
        {
            ["shares.enabled"] = enabled,
            ["shares.maxDays"] = maxDays,
        };
        using var response = await admin.PatchAsJsonAsync(
            $"{V1}/settings?level=tenant",
            new Otools.Net.Sfe.Core.Settings.Levels.SettingChanges(values),
            Json,
            Token
        );
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
    }

    private static string TokenOf(PublicShareInfo share) => share.Link![PublicShareViews.LinkStart.Length..];

    private static Action<IDictionary<string, string?>> SharesOn(Action<IDictionary<string, string?>>? more = null) =>
        settings =>
        {
            settings["Sfe:Shares:Enabled"] = "true";
            more?.Invoke(settings);
        };

    private async Task<ShareClient> AdminSharesAsync(Action<IDictionary<string, string?>> configure) =>
        await AdminSharesAsync(Factory(configure));

    private async Task<ShareClient> AdminSharesAsync(WebApplicationFactory<Program> factory) =>
        new(Keep(await ApiClients.SetUpAsync(factory, Token)), Token);

    private async Task ScanAsync(WebApplicationFactory<Program> factory)
    {
        var accounts = factory.Services.GetRequiredService<AccessService>();
        var tenant = (await accounts.GetTenantsAsync(Token)).Single(t => t.IsDefault).Id;
        var host = (await factory.Services.GetRequiredService<Api.Tenancy.TenantRegistry>().GetAsync(tenant, Token))!;
        var coordinator = host.Services.GetRequiredService<ScanCoordinator>();
        Assert.IsTrue(coordinator.TryStart(""));
        await coordinator.Completion!;
    }

    private static Task<AccessDbContext> AccessDbAsync(WebApplicationFactory<Program> factory) =>
        factory
            .Services.GetRequiredService<Microsoft.EntityFrameworkCore.IDbContextFactory<AccessDbContext>>()
            .CreateDbContextAsync();

    private WebApplicationFactory<Program> Factory(Action<IDictionary<string, string?>>? configure = null)
    {
        var factory = ApiClients.CreateFactory(_library, configure);
        _disposables.Add(factory);
        return factory;
    }

    private HttpClient Keep(HttpClient client)
    {
        _disposables.Add(client);
        return client;
    }
}
