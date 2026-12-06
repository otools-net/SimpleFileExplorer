using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.Browsing;
using Otools.Net.Sfe.Api.Endpoints.Scanning;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files.PropertyReads;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Browsing;

/// <summary>
/// Properties through HTTP. Alice is in Users (browse, download) with SpecialDir hidden from them; Carol may browse and
/// open files but not download them.
/// </summary>
[TestClass]
public sealed class PropertyRouteTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private TestLibrary _library = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _admin = null!;
    private HttpClient _alice = null!;
    private HttpClient _carol = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        _factory = ApiClients.CreateFactory(_library);
        _admin = await ApiClients.SetUpAsync(_factory, Token);
        var accounts = _factory.Services.GetRequiredService<AccessService>();
        var tenant = (await accounts.GetTenantsAsync(Token)).Single(t => t.IsDefault).Id;
        var users = (await accounts.GetBuiltInGroupAsync(tenant, BuiltInGroup.Users, Token))!;
        var readers = (
            await accounts.CreateGroupAsync(
                tenant,
                new GroupInput("Readers", Rights: [Rights.Browse, Rights.ViewFiles]),
                cancellationToken: Token
            )
        ).Value!;
        await accounts.CreateUserAsync(
            new UserInput("alice", Password: "alice-password-1", GroupIds: [users.Id]),
            null,
            Token
        );
        await accounts.CreateUserAsync(
            new UserInput("carol", Password: "carol-password-1", GroupIds: [readers.Id]),
            null,
            Token
        );
        var rules = _factory.Services.GetRequiredService<FolderRuleService>();
        Assert.AreEqual(
            AccessStatus.Ok,
            (
                await rules.SetAsync(
                    tenant,
                    new FolderRuleUpdate("SpecialDir", FolderPrincipalRef.Group(users.Id), FolderLevel.Hidden),
                    null,
                    Token
                )
            ).Status
        );
        _alice = await ApiClients.SignInAsync(_factory, "alice", "alice-password-1", Token);
        _carol = await ApiClients.SignInAsync(_factory, "carol", "carol-password-1", Token);
    }

    [TestCleanup]
    public void Cleanup()
    {
        _carol?.Dispose();
        _alice?.Dispose();
        _admin?.Dispose();
        _factory?.Dispose();
        _library.Dispose();
    }

    [TestMethod]
    public async Task AFilesPropertiesSayWhetherAChecksumIsOffered()
    {
        var alice = await GetAsync<ItemProperties>(_alice, $"{V1}/files/properties?path=Media/photo.jpg");
        var carol = await GetAsync<ItemProperties>(_carol, $"{V1}/files/properties?path=Media/photo.jpg");

        Assert.AreEqual("photo.jpg", alice.Item.Name);
        Assert.AreEqual(3 * 1024, alice.Details.Size);
        Assert.IsTrue(alice.CanChecksum);
        Assert.IsFalse(carol.CanChecksum, "Carol may not download");
        using var refused = await _carol.PostAsJsonAsync(
            $"{V1}/files/properties/checksum",
            new ChecksumRequest("Media/photo.jpg"),
            Json,
            Token
        );
        Assert.AreEqual(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.AreEqual("Root", (await GetAsync<ItemProperties>(_alice, $"{V1}/files/properties?path=")).Item.Name);
    }

    [TestMethod]
    public async Task APicturesDetailsAreReadFromTheFileOnDemand()
    {
        TestSamples.CopyPhotoTo("exif-gps-xmp.jpg", _library.FullPath("Media/tram.jpg"));
        using var raw = await _carol.GetAsync($"{V1}/files/properties/photo?path=Media/tram.jpg", Token);
        var text = await raw.Content.ReadAsStringAsync(Token);

        var photo = (await raw.Content.ReadFromJsonAsync<PhotoProperties>(Json, Token))!;
        Assert.IsTrue(photo.FromFile);
        Assert.AreEqual(new DateTime(2024, 7, 14, 10, 30, 15), photo.TakenAt);
        StringAssert.Contains(text, "\"takenAt\":\"2024-07-14T10:30:15\"", "The camera's clock, without a zone");
        Assert.AreEqual(60, photo.TakenAtOffset);
        Assert.AreEqual(("SFE Optics", "Test X100", "SFE 35mm F2"), (photo.CameraMake, photo.CameraModel, photo.Lens));
        Assert.AreEqual((2.8, 3200, 35.0), (photo.FNumber, photo.Iso, photo.FocalLength));
        Assert.AreEqual(1.0 / 250, photo.ExposureSeconds!.Value, 1e-9);
        Assert.AreEqual(38.714, photo.Latitude!.Value, 1e-6);
        Assert.AreEqual("Tram in Lisbon", photo.Title);
        CollectionAssert.AreEqual((string[])["tram", "Lisbon", "summer"], photo.Keywords.ToArray());

        var text2 = await GetAsync<PhotoProperties>(_alice, $"{V1}/files/properties/photo?path=RFile1.txt");
        Assert.AreEqual(PhotoProperties.None with { Keywords = text2.Keywords }, text2, "Not a picture: nothing");
        foreach (var path in new[] { "SpecialDir/SDEnglish.con", "Media", "Nothing.jpg", ".sfe" })
        {
            using var response = await _alice.GetAsync(
                $"{V1}/files/properties/photo?path={Uri.EscapeDataString(path)}",
                Token
            );
            Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode, path);
        }
    }

    [TestMethod]
    public async Task HiddenAndProtectedItemsHaveNoProperties()
    {
        _library.AddFile(".sfe/trash/x.txt", 10);

        foreach (var path in new[] { "SpecialDir", "SpecialDir/SDEspañol", ".sfe", "Nothing", "../Root" })
        {
            using var response = await _alice.GetAsync(
                $"{V1}/files/properties?path={Uri.EscapeDataString(path)}",
                Token
            );
            Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode, path);
        }
        using var count = await _alice.PostAsJsonAsync(
            $"{V1}/files/properties/count",
            new CountRequest("SpecialDir"),
            Json,
            Token
        );
        Assert.AreEqual(HttpStatusCode.NotFound, count.StatusCode);
    }

    [TestMethod]
    public async Task TotalsAndCountsLeaveOutWhatTheCallerDoesNotSee()
    {
        using (var scan = await _admin.PostAsJsonAsync($"{V1}/scan", new ScanRequest(""), Json, Token))
            Assert.IsTrue(scan.IsSuccessStatusCode);
        for (var attempt = 0; (await GetAsync<ScanStatus>(_admin, $"{V1}/scan")).State == ScanState.Running; attempt++)
        {
            Assert.IsLessThan(200, attempt, "The scan did not finish in time");
            await Task.Delay(50, Token);
        }

        var all = await GetAsync<FolderTotals>(_admin, $"{V1}/files/properties/totals?path=");
        var seen = await GetAsync<FolderTotals>(_alice, $"{V1}/files/properties/totals?path=");
        var counted = await CountAsync(_alice, "");

        Assert.AreEqual(21, all.Files);
        Assert.AreEqual(15, seen.Files, "SpecialDir's six files are not counted for Alice");
        Assert.AreEqual(all.Folders - 2, seen.Folders);
        Assert.AreEqual(15, counted.Files);
        Assert.AreEqual(seen.Folders, counted.Folders);
    }

    [TestMethod]
    public async Task AJobIsItsStartersOnly()
    {
        using var started = await _alice.PostAsJsonAsync(
            $"{V1}/files/properties/checksum",
            new ChecksumRequest("Media/photo.jpg", ChecksumAlgorithm.Md5),
            Json,
            Token
        );
        Assert.AreEqual(HttpStatusCode.OK, started.StatusCode, await started.Content.ReadAsStringAsync(Token));
        var job = (await started.Content.ReadFromJsonAsync<PropertyJobView>(Json, Token))!;

        using (var other = await _admin.GetAsync($"{V1}/files/properties/jobs/{job.Id}", Token))
            Assert.AreEqual(HttpStatusCode.NotFound, other.StatusCode);
        using (var stop = await _admin.DeleteAsync($"{V1}/files/properties/jobs/{job.Id}", Token))
            Assert.AreEqual(HttpStatusCode.NotFound, stop.StatusCode);
        var done = await WaitAsync(_alice, job.Id);
        Assert.AreEqual(
            Convert.ToHexStringLower(
                System.Security.Cryptography.MD5.HashData(
                    await File.ReadAllBytesAsync(_library.FullPath("Media/photo.jpg"), Token)
                )
            ),
            done.Checksum
        );
    }

    private async Task<PropertyJobView> CountAsync(HttpClient client, string path)
    {
        using var started = await client.PostAsJsonAsync(
            $"{V1}/files/properties/count",
            new CountRequest(path),
            Json,
            Token
        );
        Assert.AreEqual(HttpStatusCode.OK, started.StatusCode, await started.Content.ReadAsStringAsync(Token));
        return await WaitAsync(client, (await started.Content.ReadFromJsonAsync<PropertyJobView>(Json, Token))!.Id);
    }

    private async Task<PropertyJobView> WaitAsync(HttpClient client, string id)
    {
        for (var attempt = 0; attempt < 400; attempt++)
        {
            var job = await GetAsync<PropertyJobView>(client, $"{V1}/files/properties/jobs/{id}");
            if (job.Done)
                return job;
            await Task.Delay(25, Token);
        }
        throw new AssertFailedException("The job did not end in time.");
    }

    private async Task<T> GetAsync<T>(HttpClient client, string url)
    {
        using var response = await client.GetAsync(url, Token);
        Assert.AreEqual(
            HttpStatusCode.OK,
            response.StatusCode,
            $"{url}: {await response.Content.ReadAsStringAsync(Token)}"
        );
        return (await response.Content.ReadFromJsonAsync<T>(Json, Token))!;
    }
}
