using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Pictures;
using Otools.Net.Sfe.Core.Pictures.Comics;
using Otools.Net.Sfe.Core.Thumbnails;
using Otools.Net.Sfe.Tests.ArchiveFiles;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Pictures;

/// <summary>
/// A comic book's cover is its first page in reading order, taken out of the archive (zip, 7z, rar, tar) as ffmpeg's
/// input; the order compares the pages' paths folder by folder, numbers by their value.
/// </summary>
[TestClass]
public sealed class ComicCoverTests
{
    private TestLibrary _library = null!;

    [TestInitialize]
    public void Initialize() => _library = new TestLibrary();

    [TestCleanup]
    public void Cleanup() => _library.Dispose();

    [TestMethod]
    public void PagesAreReadInTheirNaturalOrderFolderByFolder()
    {
        string[] names =
        [
            "Chapter 10/Page 1.png",
            "Chapter 2/page 1.png",
            "Chapter 1/Page 10.png",
            "Chapter 1\\Page 2.png",
            "Chapter 1/Page 1.png",
            "Chapter 1/Extras/Page 1.png",
        ];

        CollectionAssert.AreEqual(
            new[]
            {
                "Chapter 1/Extras/Page 1.png",
                "Chapter 1/Page 1.png",
                "Chapter 1\\Page 2.png",
                "Chapter 1/Page 10.png",
                "Chapter 2/page 1.png",
                "Chapter 10/Page 1.png",
            },
            names.Order(ComicPageOrder.Instance).ToArray()
        );
    }

    [TestMethod]
    public void OnlyComicsAndPicturesAreTakenByTheirNames()
    {
        Assert.IsTrue(ComicFormats.IsComic(".CBZ") && ComicFormats.IsComic("cb7") && ComicFormats.IsComic(".cbr"));
        Assert.IsFalse(ComicFormats.IsComic(".zip"));
        Assert.IsTrue(ComicFormats.IsPage("a/b/Page 1.JPG") && ComicFormats.IsPage("x.webp"));
        Assert.IsFalse(ComicFormats.IsPage("ComicInfo.xml") || ComicFormats.IsPage("page.psd"));
        Assert.IsTrue(ThumbnailRenderer.HasThumbnail(ItemKind.File, ".cbz"));
    }

    [TestMethod]
    [DataRow("comic.cbz")]
    [DataRow("comic.cb7")]
    public async Task TheCoverIsTheFirstPageInReadingOrder(string sample)
    {
        var path = _library.FullPath($"Media/{Path.ChangeExtension("Read", Path.GetExtension(sample))}");
        File.Copy(TestSamples.ArchiveOf(sample), path);

        var cover = ComicCovers.Find(path);

        Assert.IsNotNull(cover);
        CollectionAssert.Contains(cover.Input.ToList(), "png_pipe");
        var bytes = await FedAsync(cover);
        // The PNG's width and height (IHDR): Chapter 1/Page 1 is the only page of 60 × 90.
        Assert.AreEqual((60, 90), (BigEndian(bytes, 16), BigEndian(bytes, 20)));
        Assert.AreEqual(bytes.Length.ToString(), cover.Input[cover.Input.ToList().IndexOf("-frame_size") + 1]);
    }

    [TestMethod]
    public async Task ARarComicGivesItsPicture()
    {
        var path = _library.FullPath("Media/Old.cbr");
        File.Copy(TestSamples.ThirdPartyOf("sharpcompress/Rar5.rar"), path);

        var cover = ComicCovers.Find(path);

        Assert.IsNotNull(cover);
        CollectionAssert.Contains(cover.Input.ToList(), "jpeg_pipe");
        Assert.AreEqual(0xFF, (await FedAsync(cover))[0]);
    }

    [TestMethod]
    public void AComicWithoutPicturesOrNotAnArchiveHasNone()
    {
        TestArchives.Zip(_library.Root, "Media/Texts.cbz", ("notes.txt", "no pictures"));
        TestArchives.Zip(_library.Root, "Media/Fake.cbz", ("Page 1.png", "not a picture"));
        _library.AddFile("Media/Broken.cbz", 1000);

        Assert.IsNull(ComicCovers.Find(_library.FullPath("Media/Texts.cbz")));
        Assert.IsNull(ComicCovers.Find(_library.FullPath("Media/Fake.cbz")), "a page that isn't a picture");
        Assert.IsNull(ComicCovers.Find(_library.FullPath("Media/Broken.cbz")));
    }

    private static async Task<byte[]> FedAsync(PictureSource source)
    {
        using var fed = new MemoryStream();
        await source.FeedAsync(fed, CancellationToken.None);
        return fed.ToArray();
    }

    private static int BigEndian(byte[] bytes, int at) =>
        (bytes[at] << 24) | (bytes[at + 1] << 16) | (bytes[at + 2] << 8) | bytes[at + 3];
}
