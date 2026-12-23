using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.ArchiveFiles;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Files.ZipArchives;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.ArchiveFiles;

/// <summary>
/// Comic books read through HTTP (<c>api/files/comic</c>, <see cref="ExploreRouteTests"/>): their pages in reading
/// order, each served as a picture to whoever may view the archive.
/// </summary>
public sealed partial class ExploreRouteTests
{
    private const string Comic = $"{V1}/files/comic";

    [TestMethod]
    [DataRow("comic.cbz")]
    [DataRow("comic.cb7")]
    public async Task AComicsPagesComeInReadingOrderWithoutWhatIsNoPicture(string sample)
    {
        var path = $"Media/{Path.ChangeExtension("Read", Path.GetExtension(sample))}";
        File.Copy(TestSamples.ArchiveOf(sample), _library.FullPath(path));

        var pages = await PagesAsync(_alice, path);

        CollectionAssert.AreEqual(
            new[]
            {
                "Chapter 1/Page 1.png",
                "Chapter 1/Page 2.png",
                "Chapter 1/Page 10.png",
                "Chapter 2/Page 1.png",
                "Chapter 10/Page 1.png",
            },
            pages.Pages.Select(page => page.Path).ToArray()
        );
        Assert.AreEqual((true, false, 0), (pages.Complete, pages.NeedsPassword, pages.Encrypted));
        var cover = pages.Pages[0];
        using var picture = await _alice.GetAsync(
            $"{Comic}/page/{EpubEntries.Token(path)}/{cover.Id}/{cover.Name}",
            Token
        );
        Assert.AreEqual(HttpStatusCode.OK, picture.StatusCode, await picture.Content.ReadAsStringAsync(Token));
        Assert.AreEqual("image/png", picture.Content.Headers.ContentType?.MediaType);
        Assert.IsNull(picture.Content.Headers.ContentDisposition, "a page shows inline");
        Assert.AreEqual(cover.Size, (await picture.Content.ReadAsByteArrayAsync(Token)).LongLength);
    }

    [TestMethod]
    public async Task AComicInRarIsReadAsSfeReadsRar()
    {
        File.Copy(TestSamples.ThirdPartyOf("sharpcompress/Rar5.rar"), _library.FullPath("Media/Old.cbr"));

        var pages = await PagesAsync(_alice, "Media/Old.cbr");

        Assert.AreEqual("jpg/test.jpg", pages.Pages.Single().Path, "the program and the text are no pages");
        var page = pages.Pages[0];
        using var picture = await _alice.GetAsync(
            $"{Comic}/page/{EpubEntries.Token("Media/Old.cbr")}/{page.Id}/{page.Name}",
            Token
        );
        Assert.AreEqual(HttpStatusCode.OK, picture.StatusCode, await picture.Content.ReadAsStringAsync(Token));
        Assert.AreEqual("image/jpeg", picture.Content.Headers.ContentType?.MediaType);
    }

    [TestMethod]
    public async Task ReadingAComicNeedsTheRightToViewItNotToDownloadIt()
    {
        File.Copy(TestSamples.ArchiveOf("comic.cbz"), _library.FullPath("Media/Read.cbz"));
        TestArchives.Zip(_library.Root, "Media/Read.cbz.zip", ("Page 1.png", "x"), ("notes.txt", "a text"));
        using var viewer = await ViewerAsync();
        var page = (await PagesAsync(viewer, "Media/Read.cbz")).Pages[0];
        var token = EpubEntries.Token("Media/Read.cbz");

        using (var shown = await viewer.GetAsync($"{Comic}/page/{token}/{page.Id}/{page.Name}", Token))
            Assert.AreEqual(HttpStatusCode.OK, shown.StatusCode, "viewing it is enough");
        using (var entry = await viewer.GetAsync($"{Explore}/entry/{token}/{page.Id}/{page.Name}", Token))
        {
            Assert.AreEqual(
                HttpStatusCode.Forbidden,
                entry.StatusCode,
                "the archive's files still need files.download"
            );
        }

        using (var bob = await _bob.GetAsync($"{Comic}/pages?path=Media/Read.cbz", Token))
            Assert.AreEqual(HttpStatusCode.Forbidden, bob.StatusCode, "Bob may not view files");

        var other = await PagesAsync(viewer, "Media/Read.cbz.zip");
        var text = (await ListAsync(viewer, "path=Media/Read.cbz.zip")).Items.Single(item => item.Name == "notes.txt");
        var zip = EpubEntries.Token("Media/Read.cbz.zip");
        using (var notPicture = await viewer.GetAsync($"{Comic}/page/{zip}/{text.Id}/notes.txt", Token))
            Assert.AreEqual(HttpStatusCode.NotFound, notPicture.StatusCode, "only pictures are served as pages");
        using (var wrongName = await viewer.GetAsync($"{Comic}/page/{zip}/{text.Id}/notes.png", Token))
            Assert.AreEqual(HttpStatusCode.NotFound, wrongName.StatusCode, "the name must be the entry's");
        Assert.AreEqual("Page 1.png", other.Pages.Single().Name);
    }

    /// <summary>A signed-in account whose only rights are to browse and view files.</summary>
    private async Task<HttpClient> ViewerAsync()
    {
        var accounts = _factory.Services.GetRequiredService<AccessService>();
        var tenant = (await accounts.GetTenantsAsync(Token)).Single(t => t.IsDefault).Id;
        var viewers = (
            await accounts.CreateGroupAsync(
                tenant,
                new GroupInput("Viewers", Rights: [Rights.Browse, Rights.ViewFiles]),
                cancellationToken: Token
            )
        ).Value!;
        await accounts.CreateUserAsync(
            new UserInput("carol", Password: "carol-password-1", GroupIds: [viewers.Id]),
            null,
            Token
        );
        return await ApiClients.SignInAsync(_factory, "carol", "carol-password-1", Token);
    }

    /// <summary>A comic's pages, once the archive's list is read (202 until then).</summary>
    private async Task<ComicPages> PagesAsync(HttpClient client, string path)
    {
        for (var attempt = 0; attempt < 400; attempt++)
        {
            using var response = await client.GetAsync($"{Comic}/pages?path={Uri.EscapeDataString(path)}", Token);
            if (response.StatusCode == HttpStatusCode.Accepted)
            {
                await Task.Delay(25, Token);
                continue;
            }
            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
            return (await response.Content.ReadFromJsonAsync<ComicPages>(Json, Token))!;
        }
        Assert.Fail("The comic's list was never ready.");
        return null!;
    }
}
