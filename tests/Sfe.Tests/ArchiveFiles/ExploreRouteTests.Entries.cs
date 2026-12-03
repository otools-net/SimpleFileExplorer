using System.Net;
using System.Net.Http.Json;
using Otools.Net.Sfe.Api.Endpoints.Viewers;
using Otools.Net.Sfe.Core.Files.ZipArchives;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.ArchiveFiles;

/// <summary>
/// Entries opened from an archive (<see cref="ExploreRouteTests"/>): inline only when safe, text decoded, files
/// served by their path in the archive, large entries only downloaded.
/// </summary>
public sealed partial class ExploreRouteTests
{
    [TestMethod]
    public async Task EntriesOpenSandboxedInlineOnlyWhenSafe()
    {
        var png = await File.ReadAllBytesAsync(TestSamples.PathOf("testsrc-64x48-still.png"), Token);
        var zip = Path.Combine(_library.Root, "Media", "files.zip");
        using (var file = File.Create(zip))
        using (var archive = new System.IO.Compression.ZipArchive(file, System.IO.Compression.ZipArchiveMode.Create))
        {
            using (var entry = archive.CreateEntry("pictures/still.png").Open())
                entry.Write(png);
            using (var page = new StreamWriter(archive.CreateEntry("page.html").Open()))
                page.Write("<script>alert(1)</script>");
        }
        var listing = await ListAsync(_alice, "path=Media/files.zip");
        var html = listing.Items.Single(item => item.Name == "page.html");
        var pictures = await ListAsync(
            _alice,
            $"path=Media/files.zip&folder={listing.Items.Single(item => item.Name == "pictures").Id}"
        );
        var still = pictures.Items.Single();
        var token = EpubEntries.Token("Media/files.zip");

        using (var picture = await _alice.GetAsync($"{Explore}/entry/{token}/{still.Id}/still.png", Token))
        {
            Assert.AreEqual(HttpStatusCode.OK, picture.StatusCode, await picture.Content.ReadAsStringAsync(Token));
            Assert.AreEqual("image/png", picture.Content.Headers.ContentType?.MediaType);
            Assert.IsNull(picture.Content.Headers.ContentDisposition, "a picture shows inline");
            CollectionAssert.AreEqual(png, await picture.Content.ReadAsByteArrayAsync(Token));
            StringAssert.Contains(picture.Headers.GetValues("Content-Security-Policy").Single(), "sandbox");
            using var again = new HttpRequestMessage(HttpMethod.Get, $"{Explore}/entry/{token}/{still.Id}/still.png");
            again.Headers.IfNoneMatch.Add(picture.Headers.ETag!);
            using var notModified = await _alice.SendAsync(again, Token);
            Assert.AreEqual(HttpStatusCode.NotModified, notModified.StatusCode);
        }
        using (var page = await _alice.GetAsync($"{Explore}/entry/{token}/{html.Id}/page.html", Token))
        {
            Assert.AreEqual(HttpStatusCode.OK, page.StatusCode);
            Assert.AreEqual(
                "attachment",
                page.Content.Headers.ContentDisposition?.DispositionType,
                "a page of a stranger never opens on the app's origin"
            );
        }
        using (var saved = await _alice.GetAsync($"{Explore}/entry/{token}/{still.Id}/still.png?download=true", Token))
        {
            Assert.AreEqual("attachment", saved.Content.Headers.ContentDisposition?.DispositionType);
        }

        foreach (
            var wrong in new[]
            {
                $"{token}/{still.Id}/other.png",
                $"{token}/{listing.Items[0].Id + 1000}/still.png",
                $"not-a-token!/{still.Id}/still.png",
                $"{EpubEntries.Token("Media/none.zip")}/{still.Id}/still.png",
            }
        )
        {
            using var response = await _alice.GetAsync($"{Explore}/entry/{wrong}", Token);
            Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode, wrong);
        }
        using (var bob = await _bob.GetAsync($"{Explore}/entry/{token}/{still.Id}/still.png", Token))
            Assert.AreEqual(HttpStatusCode.Forbidden, bob.StatusCode, "Bob may not open files");
    }

    [TestMethod]
    public async Task ATextEntryIsReadDecodedAndReadOnlyAndMediaAreNamed()
    {
        TestArchives.Zip(
            _library.Root,
            "Media/texts.zip",
            ("notes.txt", "first\r\nsecond\r\n"),
            ("photo.jpg", "not really"),
            ("song.mp3", "x"),
            ("data.bin", "\0\0\0binary\0")
        );
        var items = (await ListAsync(_alice, "path=Media/texts.zip")).Items.ToDictionary(item => item.Name);
        Assert.AreEqual(
            ("image", "audio", (string?)null),
            (items["photo.jpg"].Media, items["song.mp3"].Media, items["notes.txt"].Media)
        );

        using (
            var response = await _alice.GetAsync(
                $"{Explore}/text?path=Media/texts.zip&id={items["notes.txt"].Id}",
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
            var text = (await response.Content.ReadFromJsonAsync<TextFile>(Json, Token))!;
            Assert.AreEqual(("first\r\nsecond\r\n", "utf-8", "crlf"), (text.Text, text.Encoding, text.LineEnding));
            Assert.AreEqual(new TextAccess(false, false, false, false), text.Access, "an entry is never saved over");
        }
        using (
            var latin = await _alice.GetAsync(
                $"{Explore}/text?path=Media/texts.zip&id={items["notes.txt"].Id}&encoding=windows-1252",
                Token
            )
        )
        {
            Assert.AreEqual("windows-1252", (await latin.Content.ReadFromJsonAsync<TextFile>(Json, Token))!.Encoding);
        }

        using (
            var binary = await _alice.GetAsync($"{Explore}/text?path=Media/texts.zip&id={items["data.bin"].Id}", Token)
        )
        {
            Assert.AreEqual(HttpStatusCode.UnsupportedMediaType, binary.StatusCode);
        }

        using (
            var badEncoding = await _alice.GetAsync(
                $"{Explore}/text?path=Media/texts.zip&id={items["notes.txt"].Id}&encoding=ebcdic",
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.BadRequest, badEncoding.StatusCode);
        }

        using (var none = await _alice.GetAsync($"{Explore}/text?path=Media/texts.zip&id=99999", Token))
            Assert.AreEqual(HttpStatusCode.NotFound, none.StatusCode);
        using (var bob = await _bob.GetAsync($"{Explore}/text?path=Media/texts.zip&id={items["notes.txt"].Id}", Token))
        {
            Assert.AreEqual(HttpStatusCode.Forbidden, bob.StatusCode, "Bob may not open files");
        }
    }

    [TestMethod]
    public async Task AFileIsServedByItsPathInTheArchiveAndAListingGivesItsFolderPath()
    {
        TestArchives.Zip(
            _library.Root,
            "Media/site.zip",
            ("docs/readme.md", "# Hello\n\n![a](img/a.png)"),
            ("docs/img/a.png", "png bytes"),
            ("top.txt", "t")
        );
        var top = await ListAsync(_alice, "path=Media/site.zip");
        Assert.AreEqual("", top.Path);
        var docs = await ListAsync(_alice, "path=Media/site.zip&at=docs");
        Assert.AreEqual("docs", docs.Path);
        var img = await ListAsync(_alice, $"path=Media/site.zip&at={Uri.EscapeDataString("docs/img")}");
        Assert.AreEqual("docs/img", img.Path);

        var token = EpubEntries.Token("Media/site.zip");
        foreach (var at in new[] { "docs/img/a.png", "DOCS/Img/A.PNG" })
        {
            using var picture = await _alice.GetAsync($"{Explore}/entry/{token}/at/{at}", Token);
            Assert.AreEqual(HttpStatusCode.OK, picture.StatusCode, at);
            Assert.AreEqual("png bytes", await picture.Content.ReadAsStringAsync(Token));
            StringAssert.Contains(picture.Headers.GetValues("Content-Security-Policy").Single(), "sandbox");
        }
        // A path only names files of the catalog (`..` is no folder of it, and addresses drop dot segments first).
        foreach (var at in new[] { "docs/none.png", "docs", "docs/img" })
        {
            using var missing = await _alice.GetAsync($"{Explore}/entry/{token}/at/{at}", Token);
            Assert.AreEqual(HttpStatusCode.NotFound, missing.StatusCode, at);
        }
        using (var bob = await _bob.GetAsync($"{Explore}/entry/{token}/at/top.txt", Token))
            Assert.AreEqual(HttpStatusCode.Forbidden, bob.StatusCode);

        using (var text = await _alice.GetAsync($"{Explore}/text?path=Media/site.zip&at=docs/readme.md", Token))
            StringAssert.StartsWith((await text.Content.ReadFromJsonAsync<TextFile>(Json, Token))!.Text, "# Hello");
        using (
            var both = await _alice.GetAsync(
                $"{Explore}/text?path=Media/site.zip&at=top.txt&id={top.Items[0].Id}",
                Token
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.BadRequest, both.StatusCode);
        }
    }

    [TestMethod]
    public async Task LargeEntriesAreOnlyDownloaded()
    {
        Stop();
        _library.Dispose();
        _library = new TestLibrary();
        await StartAsync(settings =>
        {
            settings["Sfe:Files:Archives:MaxPreviewMegabytes"] = "1";
            settings["Sfe:Files:Archives:MaxSkippedMegabytes"] = "1";
        });
        TestArchives.Zip(_library.Root, "Media/big.zip", ("big.txt", new string('b', 2 * 1024 * 1024)));
        var big = (await ListAsync(_alice, "path=Media/big.zip")).Items.Single();
        var url = $"{Explore}/entry/{EpubEntries.Token("Media/big.zip")}/{big.Id}/big.txt";

        using (var preview = await _alice.GetAsync(url, Token))
            Assert.AreEqual(HttpStatusCode.RequestEntityTooLarge, preview.StatusCode);
        using var download = await _alice.GetAsync(url + "?download=true", Token);
        Assert.AreEqual(HttpStatusCode.OK, download.StatusCode);
        Assert.HasCount(2 * 1024 * 1024, await download.Content.ReadAsByteArrayAsync(Token));

        // Stored (as videos are): a slice of the archive, any size, with Range (a video seeks in it).
        var bytes = string.Concat(Enumerable.Range(0, 2 * 1024 * 1024 / 8).Select(i => $"{i % 10_000_000:D8}"));
        TestArchives.Zip(
            _library.Root,
            "Media/stored.zip",
            System.IO.Compression.CompressionLevel.NoCompression,
            ("clip.mp4", bytes)
        );
        var clip = (await ListAsync(_alice, "path=Media/stored.zip")).Items.Single();
        var clipUrl = $"{Explore}/entry/{EpubEntries.Token("Media/stored.zip")}/{clip.Id}/clip.mp4";
        using (var whole = await _alice.GetAsync(clipUrl, Token))
        {
            Assert.AreEqual(HttpStatusCode.OK, whole.StatusCode, "stored: over the preview's size, nothing unpacked");
            Assert.AreEqual("bytes", whole.Headers.AcceptRanges.Single());
            Assert.HasCount(bytes.Length, await whole.Content.ReadAsByteArrayAsync(Token));
        }
        using (var request = new HttpRequestMessage(HttpMethod.Get, clipUrl))
        {
            request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(1_000_000, 1_000_015);
            using var part = await _alice.SendAsync(request, Token);
            Assert.AreEqual(HttpStatusCode.PartialContent, part.StatusCode);
            Assert.AreEqual(bytes.Substring(1_000_000, 16), await part.Content.ReadAsStringAsync(Token));
        }
        using (
            var byPath = new HttpRequestMessage(
                HttpMethod.Get,
                $"{Explore}/entry/{EpubEntries.Token("Media/stored.zip")}/at/clip.mp4"
            )
        )
        {
            byPath.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(0, 7);
            using var part = await _alice.SendAsync(byPath, Token);
            Assert.AreEqual(
                (HttpStatusCode.PartialContent, "00000000"),
                (part.StatusCode, await part.Content.ReadAsStringAsync(Token))
            );
        }

        // Reached only by unpacking 2 MB before it: refused, viewed or downloaded.
        using (var file = File.Create(_library.FullPath("Media/far.tar.gz")))
        using (var gzip = new System.IO.Compression.GZipStream(file, System.IO.Compression.CompressionLevel.Fastest))
        using (var tar = new System.Formats.Tar.TarWriter(gzip, System.Formats.Tar.TarEntryFormat.Pax))
        {
            tar.WriteEntry(
                new System.Formats.Tar.PaxTarEntry(System.Formats.Tar.TarEntryType.RegularFile, "zeros.bin")
                {
                    DataStream = new MemoryStream(new byte[2 * 1024 * 1024]),
                }
            );
            tar.WriteEntry(
                new System.Formats.Tar.PaxTarEntry(System.Formats.Tar.TarEntryType.RegularFile, "after.txt")
                {
                    DataStream = new MemoryStream("after"u8.ToArray()),
                }
            );
        }
        var after = (await ListAsync(_alice, "path=Media/far.tar.gz")).Items.Single(item => item.Name == "after.txt");
        using var far = await _alice.GetAsync(
            $"{Explore}/entry/{EpubEntries.Token("Media/far.tar.gz")}/{after.Id}/after.txt?download=true",
            Token
        );
        Assert.AreEqual(HttpStatusCode.RequestEntityTooLarge, far.StatusCode);
        StringAssert.Contains(await far.Content.ReadAsStringAsync(Token), "extract it");
    }
}
