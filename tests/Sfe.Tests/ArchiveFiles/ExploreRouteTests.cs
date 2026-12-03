using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.ArchiveFiles;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files.Jobs;
using Otools.Net.Sfe.Core.Files.ZipArchives;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.ArchiveFiles;

/// <summary>
/// Archives explored through HTTP (<c>api/files/explore</c>). Alice is in Users, with SpecialDir hidden from them; Bob
/// may browse but not open files.
/// </summary>
[TestClass]
public sealed partial class ExploreRouteTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private TestLibrary _library = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _admin = null!;
    private HttpClient _alice = null!;
    private HttpClient _bob = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    private const string Explore = $"{V1}/files/explore";

    [TestInitialize]
    public Task InitializeAsync()
    {
        _library = new TestLibrary();
        return StartAsync();
    }

    private async Task StartAsync(Action<IDictionary<string, string?>>? configure = null)
    {
        _factory = ApiClients.CreateFactory(_library, configure);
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
        _bob = await ApiClients.SignInAsync(_factory, "bob", "bob-password-1", Token);
    }

    [TestCleanup]
    public void Cleanup()
    {
        Stop();
        _library.Dispose();
    }

    private void Stop()
    {
        _bob?.Dispose();
        _alice?.Dispose();
        _admin?.Dispose();
        _factory?.Dispose();
    }

    [TestMethod]
    public async Task AnArchiveIsReadOnceThenListedFolderByFolderInPages()
    {
        TestArchives.Zip(
            _library.Root,
            "Media/trip.zip",
            ("readme.txt", "hello"),
            ("Day 1/a.txt", "a"),
            ("Day 1/b.txt", "bb"),
            ("Day 1/c.txt", "ccc"),
            ("Day 2/Deep/x.txt", "x")
        );

        var root = await ListAsync(_alice, "path=Media/trip.zip");
        Assert.AreEqual(("zip", true, 5L, 0L), (root.Format, root.Complete, root.Entries, root.LeftOut));
        CollectionAssert.AreEqual(
            new[] { "Day 1", "Day 2", "readme.txt" },
            root.Items.Select(item => item.Name).ToList()
        );
        Assert.AreEqual(
            ("folder", 3L, 3L),
            (root.Items[0].Kind, root.Items[0].Files!.Value, root.Items[0].AllFiles!.Value)
        );
        Assert.AreEqual((5L, 1L + 1 + 2 + 3 + 5), (root.Folder.AllFiles!.Value, root.Folder.Size));
        Assert.IsNull(root.Next);

        var names = new List<string>();
        string? after = null;
        do
        {
            var page = await ListAsync(
                _alice,
                $"path=Media/trip.zip&folder={root.Items[0].Id}&limit=2" + (after is null ? "" : $"&after={after}")
            );
            names.AddRange(page.Items.Select(item => item.Name));
            Assert.AreEqual("Day 1", page.Trail.Last.Single().Name);
            after = page.Next;
        } while (after is not null);
        CollectionAssert.AreEqual(new[] { "a.txt", "b.txt", "c.txt" }, names);

        var deep = await ListAsync(_alice, $"path=Media/trip.zip&at={Uri.EscapeDataString("Day 2/Deep")}");
        Assert.AreEqual("x.txt", deep.Items.Single().Name);
        CollectionAssert.AreEqual(new[] { "Day 2", "Deep" }, deep.Trail.Last.Select(crumb => crumb.Name).ToList());
        using (var none = await _alice.GetAsync($"{V1}/files/explore?path=Media/trip.zip&at=Nowhere", Token))
            Assert.AreEqual(HttpStatusCode.NotFound, none.StatusCode);
        using (var badCursor = await _alice.GetAsync($"{V1}/files/explore?path=Media/trip.zip&after=nonsense", Token))
            Assert.AreEqual(HttpStatusCode.BadRequest, badCursor.StatusCode);
    }

    [TestMethod]
    public async Task AContainerIsExploredByItsBytesWhateverItsName()
    {
        File.Copy(
            Path.Combine(TestSamples.Folder, "..", "library", "Documents", "Hut stories.epub"),
            _library.FullPath("Media/book.epub")
        );
        var top = await ListAsync(_alice, "path=Media/book.epub");
        Assert.AreEqual("zip", top.Format);
        Assert.IsTrue(
            top.Items.Any(item => item.Name == "mimetype"),
            string.Join(", ", top.Items.Select(item => item.Name))
        );

        File.WriteAllText(_library.FullPath("Media/fake.docx"), "not a zip at all");
        using var fake = await _alice.GetAsync($"{V1}/files/explore?path=Media/fake.docx", Token);
        Assert.AreEqual(HttpStatusCode.Conflict, fake.StatusCode);
    }

    [TestMethod]
    public async Task TheRightsAndTheFolderRulesApply()
    {
        TestArchives.Zip(_library.Root, "SpecialDir/hidden.zip", ("a.txt", "a"));
        TestArchives.Zip(_library.Root, "Media/seen.zip", ("a.txt", "a"));
        TestArchives.Zip(_library.Root, ".sfe/trash/work.zip", ("a.txt", "a"));

        using (var bob = await _bob.GetAsync($"{V1}/files/explore?path=Media/seen.zip", Token))
            Assert.AreEqual(HttpStatusCode.Forbidden, bob.StatusCode);
        foreach (
            var path in new[]
            {
                "SpecialDir/hidden.zip",
                ".sfe/trash/work.zip",
                "Media/none.zip",
                "../Root/Media/seen.zip",
                "Media",
            }
        )
        {
            using var response = await _alice.GetAsync($"{V1}/files/explore?path={Uri.EscapeDataString(path)}", Token);
            Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode, path);
        }
        Assert.AreEqual(1L, (await ListAsync(_admin, "path=SpecialDir/hidden.zip")).Entries, "hidden from Alice only");
    }

    [TestMethod]
    public async Task WhatCanNotBeExploredAnswersSo()
    {
        await File.WriteAllTextAsync(_library.FullPath("Media/fake.zip"), "not an archive", Token);
        TestArchives.Tar(Path.Combine(_library.Root, "Media"), "one.gz", gzip: true, ("x.txt", "x"));

        foreach (var path in new[] { "Media/fake.zip", "Media/one.gz", "RFile1.txt" })
        {
            using var response = await _alice.GetAsync($"{V1}/files/explore?path={path}", Token);
            Assert.AreEqual(HttpStatusCode.Conflict, response.StatusCode, path);
            StringAssert.Contains(await response.Content.ReadAsStringAsync(Token), ExploreEndpoints.NotExplorableType);
        }
    }

    [TestMethod]
    public async Task HostileEntriesAreLeftOutOrRefused()
    {
        var zip = TestArchives.Zip(
            _library.Root,
            "Media/hostile.zip",
            ("../../evil.txt", "evil"),
            ("zeros.bin", new string('\0', 64 * 1024))
        );
        // The directory claims 1 GB for 64 KB of zeros (a few hundred bytes deflated): past the ratio allowed.
        TestArchives.PatchDirectory(zip, 24, BitConverter.GetBytes(1_000_000_000u), record: 1);

        var listing = await ListAsync(_alice, "path=Media/hostile.zip");
        Assert.AreEqual(1L, listing.LeftOut, "the name leaving the archive");
        var zeros = listing.Items.Single();
        Assert.AreEqual(1_000_000_000L, zeros.Size);
        using var refused = await _alice.GetAsync(
            $"{Explore}/entry/{EpubEntries.Token("Media/hostile.zip")}/{zeros.Id}/zeros.bin?download=true",
            Token
        );
        Assert.AreEqual(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
    }

    [TestMethod]
    public async Task ACallerStartsAFewReadsAMinuteAndAnEntryNeverStartsOne()
    {
        TestArchives.Zip(_library.Root, "Media/read.zip", ("a.txt", "a"));
        Assert.HasCount(1, (await ListAsync(_alice, "path=Media/read.zip")).Items);

        // The entry route of an archive never read answers 404 without reading it.
        TestArchives.Zip(_library.Root, "Media/never.zip", ("b.txt", "b"));
        using (
            var entry = await _alice.GetAsync($"{Explore}/entry/{EpubEntries.Token("Media/never.zip")}/2/b.txt", Token)
        )
        {
            Assert.AreEqual(HttpStatusCode.NotFound, entry.StatusCode);
        }

        // A read started per archive never read: past the limit, 429, the others' and the ones read still answer.
        var statuses = new List<HttpStatusCode>();
        for (var i = 1; i < CatalogBuildLimits.PerMinute; i++)
        {
            TestArchives.Zip(_library.Root, $"Media/many{i}.zip", ("c.txt", "c"));
            using var response = await _alice.GetAsync($"{V1}/files/explore?path=Media/many{i}.zip", Token);
            statuses.Add(response.StatusCode);
        }
        Assert.DoesNotContain(HttpStatusCode.TooManyRequests, statuses, "read.zip and these: the limit");
        using (var refused = await _alice.GetAsync($"{V1}/files/explore?path=Media/never.zip", Token))
        {
            Assert.AreEqual(HttpStatusCode.TooManyRequests, refused.StatusCode);
            StringAssert.Contains(await refused.Content.ReadAsStringAsync(Token), "wait a minute");
        }
        Assert.HasCount(1, (await ListAsync(_alice, "path=Media/read.zip")).Items, "an archive read already is listed");
        Assert.HasCount(
            1,
            (await ListAsync(_admin, "path=Media/never.zip")).Items,
            "another caller has their own limit"
        );
    }

    /// <summary>Starts an extraction and follows it to its end.</summary>
    private async Task<FileJobView> ExtractAsync(HttpClient client, ExtractRequest request)
    {
        using var started = await client.PostAsJsonAsync($"{V1}/files/jobs/extract", request, Json, Token);
        Assert.AreEqual(HttpStatusCode.Accepted, started.StatusCode, await started.Content.ReadAsStringAsync(Token));
        var view = (await started.Content.ReadFromJsonAsync<FileJobView>(Json, Token))!;
        for (var attempt = 0; attempt < 400 && view.State is FileJobState.Running; attempt++)
        {
            await Task.Delay(25, Token);
            view = (await client.GetFromJsonAsync<FileJobView>($"{V1}/files/jobs/{view.Id}", Json, Token))!;
        }
        Assert.AreEqual(FileJobState.Completed, view.State);
        return view;
    }

    private Task<HttpResponseMessage> UnlockAsync(HttpClient client, string path, string password) =>
        client.PostAsJsonAsync($"{Explore}/unlock", new ArchiveUnlockRequest(path, password), Token);

    private async Task<string> UnlockedAsync(HttpClient client, string path, string password)
    {
        using var response = await UnlockAsync(client, path, password);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        return (await response.Content.ReadFromJsonAsync<ArchiveUnlocked>(Json, Token))!.Unlock;
    }

    /// <summary>A folder's page, once the archive's list is read (202 until then).</summary>
    private async Task<ArchiveListing> ListAsync(HttpClient client, string query, string? unlock = null)
    {
        for (var attempt = 0; attempt < 400; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"{V1}/files/explore?{query}");
            if (unlock is not null)
                request.Headers.Add(ExploreEndpoints.UnlockHeader, unlock);
            using var response = await client.SendAsync(request, Token);
            if (response.StatusCode == HttpStatusCode.Accepted)
            {
                await Task.Delay(25, Token);
                continue;
            }
            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
            return (await response.Content.ReadFromJsonAsync<ArchiveListing>(Json, Token))!;
        }
        Assert.Fail("The archive's list was never ready.");
        return null!;
    }
}
