using System.IO.Compression;
using System.Text;
using Otools.Net.Sfe.Core.Pictures.Office;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Pictures;

/// <summary>
/// The thumbnails office documents hold (agents/docs/features/office-previews.md): the committed samples (made by
/// make-formats.mjs through make-office.mjs), and zips written here for what a program may write differently or what
/// a hostile file may hold: an EMF thumbnail, broken relationships, a file that is no zip, a zip bomb.
/// </summary>
[TestClass]
public sealed class OfficeThumbnailTests
{
    private static readonly byte[] Jpeg = File.ReadAllBytes(TestSamples.PathOf("testsrc-160x120.jpg"));
    private static readonly byte[] Png = File.ReadAllBytes(TestSamples.PathOf("testsrc-64x48-still.png"));

    private const string Thumbnail = "http://schemas.openxmlformats.org/package/2006/relationships/metadata/thumbnail";

    public TestContext TestContext { get; set; } = null!;

    private string _folder = null!;

    [TestInitialize]
    public void Initialize()
    {
        _folder = Path.Combine(Path.GetTempPath(), "sfe-tests", "office-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
    }

    [TestCleanup]
    public void Cleanup() => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void WordAndExcelDocumentsShowTheJpegTheirRelationshipsName()
    {
        foreach (var name in new[] { "report.docx", "budget.xlsx", "slides.pptx" })
        {
            var thumbnail = OfficeThumbnails.Find(TestSamples.FormatOf(name));

            Assert.IsNotNull(thumbnail, name);
            Assert.AreEqual("jpeg_pipe", thumbnail.Demuxer, name);
            CollectionAssert.AreEqual(Jpeg, thumbnail.Bytes, name);
        }
    }

    [TestMethod]
    public void OpenDocumentFilesShowTheirPngThumbnail()
    {
        foreach (var name in new[] { "letter.odt", "budget.ods" })
        {
            var thumbnail = OfficeThumbnails.Find(TestSamples.FormatOf(name));

            Assert.IsNotNull(thumbnail, name);
            Assert.AreEqual("png_pipe", thumbnail.Demuxer, name);
            CollectionAssert.AreEqual(Png, thumbnail.Bytes, name);
        }
    }

    [TestMethod]
    public void ARelationshipMayNameAnotherPartAndAPng()
    {
        var file = Zip(
            "a.pptx",
            deflate: true,
            ("_rels/.rels", Encoding.UTF8.GetBytes(Relationships("/Pictures/Cover.PNG"))),
            ("pictures/cover.png", Png),
            ("docProps/thumbnail.jpeg", Jpeg)
        );

        var thumbnail = OfficeThumbnails.Find(file);

        Assert.AreEqual("png_pipe", thumbnail?.Demuxer);
    }

    [TestMethod]
    public void WithoutRelationshipsOrWithBrokenOnesTheUsualPartIsTaken()
    {
        var bare = Zip("bare.docx", deflate: false, ("docProps/thumbnail.jpeg", Jpeg));
        var doctype = "<?xml version=\"1.0\"?><!DOCTYPE r [<!ENTITY x SYSTEM \"file:///etc/passwd\">]><r>&x;</r>";
        var hostile = Zip(
            "hostile.docx",
            deflate: false,
            ("_rels/.rels", Encoding.UTF8.GetBytes(doctype)),
            ("docProps/thumbnail.jpeg", Jpeg)
        );

        Assert.AreEqual("jpeg_pipe", OfficeThumbnails.Find(bare)?.Demuxer);
        Assert.AreEqual("jpeg_pipe", OfficeThumbnails.Find(hostile)?.Demuxer);
    }

    [TestMethod]
    public void NothingForAnEmfThumbnailAnotherExtensionOrAFileThatIsNoZip()
    {
        var emf = Zip(
            "emf.docx",
            deflate: false,
            ("_rels/.rels", Encoding.UTF8.GetBytes(Relationships("docProps/thumbnail.emf"))),
            ("docProps/thumbnail.emf", [0x01, 0x00, 0x00, 0x00, 0x6C, 0x00, 0x00, 0x00, 0x20, 0x45, 0x4D, 0x46])
        );
        var notZip = Path.Combine(_folder, "text.docx");
        File.WriteAllText(notZip, "Just some words, no zip.");
        var otherExtension = Zip("photos.zip", deflate: false, ("docProps/thumbnail.jpeg", Jpeg));
        var truncated = Path.Combine(_folder, "cut.docx");
        File.WriteAllBytes(truncated, File.ReadAllBytes(TestSamples.FormatOf("report.docx"))[..200]);

        Assert.IsNull(OfficeThumbnails.Find(emf));
        Assert.IsNull(OfficeThumbnails.Find(notZip));
        Assert.IsNull(OfficeThumbnails.Find(otherExtension));
        Assert.IsNull(OfficeThumbnails.Find(truncated));
    }

    [TestMethod]
    public void AThumbnailLargerThanTheLimitIsNotRead()
    {
        var large = new byte[OfficeThumbnails.MaxThumbnailBytes + 1];
        Jpeg.CopyTo(large, 0);
        var file = Zip("large.docx", deflate: true, ("docProps/thumbnail.jpeg", large));

        Assert.IsNull(OfficeThumbnails.Find(file));
    }

    [TestMethod]
    public void AZipBombDeclaringASmallThumbnailIsStoppedAtItsDeclaredSize()
    {
        // 64 MB of zeros deflated to a few KB, its sizes in the zip changed to say 1000 bytes.
        var bomb = new byte[64 * 1024 * 1024];
        Jpeg.CopyTo(bomb, 0);
        var file = Zip("bomb.docx", deflate: true, ("docProps/thumbnail.jpeg", bomb));
        DeclareSize(file, "docProps/thumbnail.jpeg", 1000);

        Assert.IsNull(OfficeThumbnails.Find(file));
    }

    private static string Relationships(string target) =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>"
        + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
        + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/"
        + "officeDocument\" Target=\"word/document.xml\"/>"
        + $"<Relationship Id=\"rId2\" Type=\"{Thumbnail}\" Target=\"{target}\"/></Relationships>";

    private string Zip(string name, bool deflate, params (string Name, byte[] Data)[] entries)
    {
        var path = Path.Combine(_folder, name);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (entryName, data) in entries)
        {
            var level = deflate ? CompressionLevel.Optimal : CompressionLevel.NoCompression;
            using var stream = zip.CreateEntry(entryName, level).Open();
            stream.Write(data);
        }
        return path;
    }

    /// <summary>
    /// Writes <paramref name="size"/> as an entry's uncompressed size, in its local and central headers.
    /// </summary>
    private static void DeclareSize(string path, string entryName, uint size)
    {
        var bytes = File.ReadAllBytes(path);
        var name = Encoding.UTF8.GetBytes(entryName);
        for (var i = 0; i + 46 < bytes.Length; i++)
        {
            var local = BitConverter.ToUInt32(bytes, i) == 0x04034b50 && Matches(bytes, i + 30, name);
            var central = BitConverter.ToUInt32(bytes, i) == 0x02014b50 && Matches(bytes, i + 46, name);
            if (local)
                BitConverter.TryWriteBytes(bytes.AsSpan(i + 22, 4), size);
            if (central)
                BitConverter.TryWriteBytes(bytes.AsSpan(i + 24, 4), size);
        }
        File.WriteAllBytes(path, bytes);
    }

    private static bool Matches(byte[] bytes, int at, byte[] name) =>
        at + name.Length <= bytes.Length && bytes.AsSpan(at, name.Length).SequenceEqual(name);
}
