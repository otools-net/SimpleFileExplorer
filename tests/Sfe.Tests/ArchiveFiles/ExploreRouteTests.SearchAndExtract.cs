using System.Net;
using System.Net.Http.Json;
using Otools.Net.Sfe.Api.Endpoints.ArchiveFiles;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.Jobs;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.ArchiveFiles;

/// <summary>
/// Searching inside an archive and extracting from it (<see cref="ExploreRouteTests"/>).
/// </summary>
public sealed partial class ExploreRouteTests
{
    [TestMethod]
    public async Task TheEntriesChosenInTheListingAreExtracted()
    {
        TestArchives.Zip(
            _library.Root,
            "Media/trip.zip",
            ("readme.txt", "hello"),
            ("Day 1/a.txt", "a"),
            ("Day 2/b.txt", "b")
        );
        var root = await ListAsync(_admin, "path=Media/trip.zip");
        var day1 = root.Items.Single(item => item.Name == "Day 1");
        var readme = root.Items.Single(item => item.Name == "readme.txt");

        // Alice (Users) has no right to extract; the jobs route doesn't take extractions.
        using (
            var refused = await _alice.PostAsJsonAsync(
                $"{V1}/files/jobs/extract",
                new ExtractRequest("Media/trip.zip", "ChildDir"),
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.Forbidden, refused.StatusCode);
        }

        using (
            var wrongRoute = await _admin.PostAsJsonAsync(
                $"{V1}/files/jobs",
                new FileJobRequest(FileJobKind.Extract, ["Media/trip.zip"], "ChildDir"),
                Json,
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.BadRequest, wrongRoute.StatusCode);
        }

        var job = await ExtractAsync(
            _admin,
            new ExtractRequest("Media/trip.zip", "ChildDir", NewFolder: false, Folders: [day1.Id], Files: [readme.Id])
        );

        Assert.AreEqual(FileOperationStatus.Done, job.Results.Single().Status, job.Results.Single().Message);
        Assert.AreEqual("hello", File.ReadAllText(_library.FullPath("ChildDir/readme.txt")));
        Assert.AreEqual("a", File.ReadAllText(_library.FullPath("ChildDir/Day 1/a.txt")));
        Assert.IsFalse(Directory.Exists(_library.FullPath("ChildDir/Day 2")));
    }

    [TestMethod]
    public async Task AnArchiveIsSearchedByNameWithTheFolderOfEachFound()
    {
        TestArchives.Zip(
            _library.Root,
            "Media/trip.zip",
            ("Day 1/summit.jpg", "s"),
            ("Day 2/Summit notes.txt", "n"),
            ("readme.txt", "r")
        );
        await ListAsync(_alice, "path=Media/trip.zip");

        using var response = await _alice.GetAsync($"{Explore}/search?path=Media/trip.zip&q=SUMMIT", Token);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        var found = (await response.Content.ReadFromJsonAsync<ArchiveSearch>(Json, Token))!;
        CollectionAssert.AreEquivalent(
            new[] { ("summit.jpg", "Day 1"), ("Summit notes.txt", "Day 2") },
            found.Items.Select(item => (item.Name, item.Where)).ToList()
        );
        Assert.IsNull(found.Next);

        using (var tooShort = await _alice.GetAsync($"{Explore}/search?path=Media/trip.zip&q=s", Token))
            Assert.AreEqual(HttpStatusCode.BadRequest, tooShort.StatusCode);
        using (var badCursor = await _alice.GetAsync($"{Explore}/search?path=Media/trip.zip&q=summit&after=x1", Token))
        {
            Assert.AreEqual(HttpStatusCode.BadRequest, badCursor.StatusCode);
        }

        using (var hidden = await _alice.GetAsync($"{Explore}/search?path=SpecialDir/trip.zip&q=summit", Token))
            Assert.AreEqual(HttpStatusCode.NotFound, hidden.StatusCode);
    }

    [TestMethod]
    public async Task AFolderOfAnArchiveIsSearchedAloneWithListingCursors()
    {
        TestArchives.Zip(
            _library.Root,
            "Media/trip.zip",
            ("Day 1/summit.jpg", "s"),
            ("Day 1/Summit 2.jpg", "s"),
            ("Day 1/Summit dir/a.txt", "a"),
            ("Day 1/other.txt", "o"),
            ("Day 2/Summit notes.txt", "n")
        );
        var day1 = (await ListAsync(_alice, "path=Media/trip.zip")).Items.Single(item => item.Name == "Day 1").Id;

        using (
            var response = await _alice.GetAsync(
                $"{Explore}/search?path=Media/trip.zip&q=SUMMIT&folder={day1}&limit=2",
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
            var first = (await response.Content.ReadFromJsonAsync<ArchiveSearch>(Json, Token))!;
            CollectionAssert.AreEqual(
                new[] { ("Summit dir", "folder"), ("Summit 2.jpg", "file") },
                first.Items.Select(item => (item.Name, item.Kind)).ToList()
            );
            Assert.IsTrue(first.Items.All(item => item.Where is null));
            Assert.IsNotNull(first.Next);

            using var rest = await _alice.GetAsync(
                $"{Explore}/search?path=Media/trip.zip&q=SUMMIT&folder={day1}&after={first.Next}",
                Token
            );
            var second = (await rest.Content.ReadFromJsonAsync<ArchiveSearch>(Json, Token))!;
            CollectionAssert.AreEqual(new[] { "summit.jpg" }, second.Items.Select(item => item.Name).ToList());
            Assert.IsNull(second.Next);
        }
        using (
            var searchCursor = await _alice.GetAsync(
                $"{Explore}/search?path=Media/trip.zip&q=summit&folder={day1}&after=f10",
                Token
            )
        )
        {
            Assert.AreEqual(
                HttpStatusCode.BadRequest,
                searchCursor.StatusCode,
                "a folder's pages go on with listing cursors"
            );
        }

        using (var noFolder = await _alice.GetAsync($"{Explore}/search?path=Media/trip.zip&q=summit&folder=999", Token))
        {
            Assert.AreEqual(HttpStatusCode.NotFound, noFolder.StatusCode);
        }
    }

    [TestMethod]
    public async Task AnArchiveIsExtractedAtTheRootOfTheLibrary()
    {
        TestArchives.Zip(_library.Root, "README.zip", ("README.md", "from the zip"));

        var job = await ExtractAsync(_admin, new ExtractRequest("README.zip", "", NewFolder: false));

        Assert.AreEqual(FileOperationStatus.Done, job.Results.Single().Status, job.Results.Single().Message);
        Assert.AreEqual("from the zip", File.ReadAllText(_library.FullPath("README.md")));
        using var noTarget = await _admin.PostAsJsonAsync(
            $"{V1}/files/jobs/extract",
            new ExtractRequest("README.zip", null),
            Token
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, noTarget.StatusCode);
    }

    [TestMethod]
    public async Task AnArchiveWhoseNamesAreEncryptedIsExtractedWithItsUnlock()
    {
        File.Copy(TestSamples.ArchiveOf("tree-names-encrypted.7z"), _library.FullPath("Media/hidden.7z"));
        await ListAsync(_admin, "path=Media/hidden.7z");
        using (
            var locked = await _admin.PostAsJsonAsync(
                $"{V1}/files/jobs/extract",
                new ExtractRequest("Media/hidden.7z", "Media", Files: [1]),
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.Forbidden, locked.StatusCode, "ids of a list not read: its password first");
        }

        var unlock = await UnlockedAsync(_admin, "Media/hidden.7z", "secret");
        var top = await ListAsync(_admin, "path=Media/hidden.7z", unlock);
        var readme = top.Items.Single(item => item.Name == "readme.txt");

        var job = await ExtractAsync(
            _admin,
            new ExtractRequest("Media/hidden.7z", "Media", Files: [readme.Id], Unlock: unlock)
        );

        Assert.AreEqual(FileOperationStatus.Done, job.Results.Single().Status, job.Results.Single().Message);
        Assert.AreEqual(
            "An archive made for the tests.\n",
            File.ReadAllText(_library.FullPath("Media/hidden/readme.txt"))
        );
        Assert.IsFalse(Directory.Exists(_library.FullPath("Media/hidden/Photos")));
        using var listed = await _admin.GetAsync($"{V1}/files/jobs", Token);
        Assert.DoesNotContain("secret", await listed.Content.ReadAsStringAsync(Token));
    }
}
