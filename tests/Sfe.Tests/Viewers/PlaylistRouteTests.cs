using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.Viewers;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Viewers;

/// <summary>
/// Playlists through HTTP (<c>api/files/playlist</c>): each entry with its file, as the caller may open it. Alice is
/// in Users, with SpecialDir hidden from her; Bob may browse but not open files.
/// </summary>
[TestClass]
public sealed class PlaylistRouteTests
{
    private const string V1 = "/api/v1";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private TestLibrary _library = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _admin = null!;
    private HttpClient _alice = null!;
    private HttpClient _bob = null!;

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
        var browsers = (
            await accounts.CreateGroupAsync(
                tenant,
                new GroupInput("Browsers", Rights: [Rights.Browse]),
                cancellationToken: Token
            )
        ).Value!;
        await accounts.CreateUserAsync(
            new UserInput("alice", Password: "alice-password-1", GroupIds: [users.Id]),
            null,
            Token
        );
        await accounts.CreateUserAsync(
            new UserInput("bob", Password: "bob-password-1", GroupIds: [browsers.Id]),
            null,
            Token
        );
        var hidden = new FolderRuleUpdate("SpecialDir", FolderPrincipalRef.Group(users.Id), FolderLevel.Hidden);
        var rules = _factory.Services.GetRequiredService<FolderRuleService>();
        Assert.AreEqual(AccessStatus.Ok, (await rules.SetAsync(tenant, hidden, null, Token)).Status);
        _alice = await ApiClients.SignInAsync(_factory, "alice", "alice-password-1", Token);
        _bob = await ApiClients.SignInAsync(_factory, "bob", "bob-password-1", Token);
    }

    [TestCleanup]
    public void Cleanup()
    {
        _bob?.Dispose();
        _alice?.Dispose();
        _admin?.Dispose();
        _factory?.Dispose();
        _library.Dispose();
    }

    [TestMethod]
    public async Task EachEntryComesWithItsFileWhenTheCallerMayOpenIt()
    {
        _library.AddFile("Music/Rock/One.mp3", 10);
        _library.AddFile("Music/Two.mp3", 10);
        _library.AddFile("SpecialDir/Secret.mp3", 10);
        Write(
            "Music/Lists/Mix.m3u8",
            $"""
            #EXTM3U
            #EXTINF:95,Ana - One
            ..\Rock\One.mp3
            ../Two.mp3
            ../../SpecialDir/Secret.mp3
            Gone.mp3
            https://example/radio.mp3
            {_library.FullPath("Music/Two.mp3")}
            """
        );

        var playlist = await PlaylistAsync(_alice, "Music/Lists/Mix.m3u8");

        Assert.AreEqual("Music/Lists/Mix.m3u8", playlist.Path);
        Assert.IsFalse(playlist.Truncated);
        CollectionAssert.AreEqual(
            new[] { "found", "found", "missing", "missing", "web", "found" },
            playlist.Entries.Select(e => e.State).ToArray()
        );
        var first = playlist.Entries[0];
        Assert.AreEqual(@"..\Rock\One.mp3", first.Text);
        Assert.AreEqual("Ana - One", first.Title);
        Assert.AreEqual(95, first.Duration);
        Assert.AreEqual("Music/Rock/One.mp3", first.Item?.Path);
        Assert.AreEqual("Music/Two.mp3", playlist.Entries[5].Item?.Path);
        Assert.IsNull(playlist.Entries[2].Item, "hidden from Alice: told as missing, not as hidden");

        var admin = await PlaylistAsync(_admin, "Music/Lists/Mix.m3u8");
        Assert.AreEqual("SpecialDir/Secret.mp3", admin.Entries[2].Item?.Path);
    }

    [TestMethod]
    public async Task OnlyPlaylistsThatTheCallerMayOpenAreRead()
    {
        Write("Music/List.m3u", "a.mp3");
        Write("Music/List.txt", "a.mp3");
        Write("SpecialDir/List.m3u", "a.mp3");

        Assert.AreEqual(HttpStatusCode.Forbidden, await StatusAsync(_bob, "Music/List.m3u"), "Bob may not open files");
        Assert.AreEqual(HttpStatusCode.NotFound, await StatusAsync(_alice, "SpecialDir/List.m3u"), "hidden");
        Assert.AreEqual(HttpStatusCode.NotFound, await StatusAsync(_alice, "Music/None.m3u"));
        Assert.AreEqual(HttpStatusCode.BadRequest, await StatusAsync(_alice, "Music/List.txt"), "not a playlist");
        Assert.AreEqual(HttpStatusCode.OK, await StatusAsync(_alice, "Music/List.m3u"));
    }

    private void Write(string relative, string text)
    {
        var full = _library.FullPath(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
    }

    private async Task<HttpStatusCode> StatusAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync($"{V1}/files/playlist?path={Uri.EscapeDataString(path)}", Token);
        return response.StatusCode;
    }

    private async Task<PlaylistView> PlaylistAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync($"{V1}/files/playlist?path={Uri.EscapeDataString(path)}", Token);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        return (await response.Content.ReadFromJsonAsync<PlaylistView>(Json, Token))!;
    }
}
