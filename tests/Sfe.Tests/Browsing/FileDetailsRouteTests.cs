using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.Browsing;
using Otools.Net.Sfe.Api.Endpoints.Sharing;
using Otools.Net.Sfe.Api.Tenancy;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Access.Sharing;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Tests.Infrastructure;
using Otools.Net.Sfe.Tests.Sharing;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.Browsing;

/// <summary>
/// The details panel's one request, <c>GET files/details</c> (agents/docs/features/details-panel.md): the properties,
/// the count of previous versions, the caller's working public links of the item, the photo details the index kept.
/// Carol may browse and open files, but not share them.
/// </summary>
[TestClass]
public sealed class FileDetailsRouteTests
{
    private TestLibrary _library = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _admin = null!;
    private HttpClient _carol = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        _factory = ApiClients.CreateFactory(_library, settings => settings["Sfe:Shares:Enabled"] = "true");
        _admin = await ApiClients.SetUpAsync(_factory, Token);
        var accounts = _factory.Services.GetRequiredService<AccessService>();
        var tenant = (await accounts.GetTenantsAsync(Token)).Single(t => t.IsDefault).Id;
        var readers = (
            await accounts.CreateGroupAsync(
                tenant,
                new GroupInput("Readers", Rights: [Rights.Browse, Rights.ViewFiles]),
                cancellationToken: Token
            )
        ).Value!;
        await accounts.CreateUserAsync(
            new UserInput("carol", Password: "carol-password-1", GroupIds: [readers.Id]),
            null,
            Token
        );
        _carol = await ApiClients.SignInAsync(_factory, "carol", "carol-password-1", Token);
    }

    [TestCleanup]
    public void Cleanup()
    {
        _carol?.Dispose();
        _admin?.Dispose();
        _factory?.Dispose();
        _library.Dispose();
    }

    [TestMethod]
    public async Task AFilesDetailsCountItsVersionsAndTheCallersWorkingLinks()
    {
        await AddVersionsAsync("Media/photo.jpg", "Media/photo.jpg", "Media/other.jpg");
        var shares = new ShareClient(_admin, Token);
        await shares.CreateAsync(new PublicShareInput { Path = "Media/photo.jpg" });
        var ended = await shares.CreateAsync(new PublicShareInput { Path = "Media/photo.jpg" });
        await shares.CreateAsync(new PublicShareInput { Path = "Media" });
        Assert.AreEqual(HttpStatusCode.NoContent, await shares.EndAsync(ended.Id));

        var admin = await GetAsync(_admin, "Media/photo.jpg");
        var carol = await GetAsync(_carol, "Media/photo.jpg");
        var folder = await GetAsync(_admin, "Media");

        Assert.AreEqual("photo.jpg", admin.Item.Name);
        Assert.AreEqual(3 * 1024, admin.Details.Size);
        Assert.AreEqual(2, admin.Versions, "The other file's version is not counted");
        Assert.AreEqual(1, admin.Shares, "The ended link and the folder's are not counted");
        Assert.IsTrue(admin.CanChecksum);
        Assert.IsNotNull(admin.Access);
        Assert.AreEqual(2, carol.Versions, "Whoever may open the file sees its versions");
        Assert.IsNull(carol.Shares, "Carol may not share: no count");
        Assert.IsNull(folder.Versions, "A folder has no versions");
        Assert.AreEqual(1, folder.Shares);
        Assert.IsNull(folder.Photo);
    }

    [TestMethod]
    public async Task APicturesDetailsComeFromTheIndexOnceAScanHasReadThem()
    {
        TestSamples.CopyPhotoTo("exif-gps-xmp.jpg", _library.FullPath("Media/tram.jpg"));

        var before = await GetAsync(_admin, "Media/tram.jpg");
        await ScanAsync();
        var after = await GetAsync(_admin, "Media/tram.jpg");
        var text = await GetAsync(_admin, "RFile1.txt");

        Assert.IsNull(before.Photo, "Not scanned yet: the panel reads the file instead");
        Assert.IsNotNull(after.Photo);
        Assert.IsFalse(after.Photo.FromFile, "Never read from the file here");
        Assert.IsNotNull(after.Photo.TakenAt);
        Assert.IsNotNull(after.Photo.CameraModel);
        Assert.IsNotNull(after.Photo.Latitude);
        Assert.IsNull(after.Photo.Lens, "Not kept by the index");
        Assert.IsNull(text.Photo);
        Assert.AreEqual(0, text.Versions);
    }

    [TestMethod]
    public async Task WhatTheCallerDoesNotSeeHasNoDetails()
    {
        Assert.AreEqual(HttpStatusCode.NotFound, await StatusAsync(_admin, "Media/missing.jpg"));
        Assert.AreEqual(HttpStatusCode.NotFound, await StatusAsync(_admin, "../outside.txt"));
        Assert.AreEqual("Root", (await GetAsync(_admin, "")).Item.Name);
        Assert.IsNull((await GetAsync(_admin, "")).Shares, "The library's top is never shared");
    }

    private async Task<FileDetails> GetAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(Url(path), Token);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        return (await response.Content.ReadFromJsonAsync<FileDetails>(Json, Token))!;
    }

    private async Task<HttpStatusCode> StatusAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(Url(path), Token);
        return response.StatusCode;
    }

    private static string Url(string path) => $"{V1}/files/details?path={Uri.EscapeDataString(path)}";

    /// <summary>Previous versions of these files, as the editors' saves over keep them in the trash.</summary>
    private async Task AddVersionsAsync(params string[] paths)
    {
        await using var db = await IndexDbAsync();
        foreach (var path in paths)
        {
            db.TrashEntries.Add(
                new TrashEntry
                {
                    Path = path,
                    Name = Path.GetFileName(path),
                    Kind = TrashEntryKind.PreviousVersion,
                    DeletedAt = DateTime.UtcNow,
                    Folder = Guid.NewGuid().ToString("N"),
                }
            );
        }

        await db.SaveChangesAsync(Token);
    }

    private async Task<IServiceProvider> SpaceAsync()
    {
        var accounts = _factory.Services.GetRequiredService<AccessService>();
        var tenant = (await accounts.GetTenantsAsync(Token)).Single(t => t.IsDefault).Id;
        var host = (await _factory.Services.GetRequiredService<TenantRegistry>().GetAsync(tenant, Token))!;
        return host.Services;
    }

    private async Task<SfeDbContext> IndexDbAsync() =>
        await (await SpaceAsync())
            .GetRequiredService<IDbContextFactory<SfeDbContext>>()
            .CreateDbContextAsync(Token);

    private async Task ScanAsync()
    {
        var coordinator = (await SpaceAsync()).GetRequiredService<ScanCoordinator>();
        Assert.IsTrue(coordinator.TryStart(""));
        await coordinator.Completion!;
    }
}
