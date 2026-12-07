using System.Text;
using Otools.Net.Sfe.Core.Pictures;
using Otools.Net.Sfe.Core.Pictures.Design;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Pictures.Design;

/// <summary>
/// The previews Illustrator and EPS files carry: the TIFF of a DOS EPS header, Photoshop's hex comments, the XMP
/// thumbnail; nothing when there is none. Checked by what is written to ffmpeg's input (no ffmpeg needed).
/// </summary>
[TestClass]
public sealed class DesignPreviewTests
{
    private TestLibrary _library = null!;

    public TestContext TestContext { get; set; } = null!;

    private static byte[] Jpeg => File.ReadAllBytes(TestSamples.PathOf("testsrc-160x120.jpg"));

    [TestInitialize]
    public void Initialize() => _library = new TestLibrary();

    [TestCleanup]
    public void Cleanup() => _library.Dispose();

    [TestMethod]
    public async Task AnIllustratorFileGivesItsXmpThumbnail()
    {
        var source = DesignPictures.Open(TestSamples.FormatOf("artwork.ai"));

        Assert.IsNotNull(source);
        CollectionAssert.Contains(source.Input.ToList(), "jpeg_pipe");
        CollectionAssert.AreEqual(Jpeg, await FedAsync(source));
    }

    [TestMethod]
    public async Task AnEpsWithABinaryHeaderGivesItsTiffPreview()
    {
        var source = DesignPictures.Open(TestSamples.FormatOf("logo.eps"));

        Assert.IsNotNull(source);
        CollectionAssert.Contains(source.Input.ToList(), "tiff_pipe");
        var tiff = await FedAsync(source);
        CollectionAssert.AreEqual(new byte[] { 0x49, 0x49, 0x2A, 0 }, tiff[..4]);
    }

    [TestMethod]
    public async Task APhotoshopEpsGivesTheThumbnailOfItsHexComments()
    {
        var source = DesignPictures.Open(TestSamples.FormatOf("photo.eps"));

        Assert.IsNotNull(source);
        CollectionAssert.AreEqual(Jpeg, await FedAsync(source));
    }

    [TestMethod]
    public void FilesWithoutAPreviewGiveNothing()
    {
        var plain = Write("plain.eps", "%!PS-Adobe-3.0 EPSF-3.0\n%%BoundingBox: 0 0 10 10\nshowpage\n");
        var broken = Write("broken.eps", "%!PS-Adobe-3.0\n%BeginPhotoshop: 99999999999\n% 3842494D\n");
        var notJpeg = Write("art.ai", "%PDF-1.6\n<xmpGImg:image>SGVsbG8gd29ybGQ=</xmpGImg:image>\n");

        Assert.IsNull(DesignPictures.Open(plain));
        Assert.IsNull(DesignPictures.Open(broken), "a length too large is refused, never allocated");
        Assert.IsNull(DesignPictures.Open(notJpeg), "only a JPEG is given to ffmpeg");
    }

    [TestMethod]
    public void AnXmpThumbnailAsAnAttributeAndOverChunksIsFound()
    {
        var base64 = Convert.ToBase64String(Jpeg);
        // The property's name straddles the first megabyte, and line breaks are entities.
        var padding = new string(' ', (1 << 20) - 5);
        var text = $"{padding}<rdf:li xmpGImg:image=\"{base64[..40]}&#xA;{base64[40..]}\"/>";
        using var stream = new MemoryStream(Encoding.ASCII.GetBytes(text));

        CollectionAssert.AreEqual(Jpeg, XmpThumbnails.Find(stream, stream.Length));
    }

    private string Write(string name, string text)
    {
        var path = _library.FullPath(name);
        File.WriteAllText(path, text, Encoding.Latin1);
        return path;
    }

    private async Task<byte[]> FedAsync(PictureSource source)
    {
        using var input = new MemoryStream();
        await source.FeedAsync(input, TestContext.CancellationToken);
        return input.ToArray();
    }
}
