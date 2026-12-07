using System.Text;
using Otools.Net.Sfe.Core.Branding;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Branding;

/// <summary>
/// A logo or sign-in picture is anyone's bytes until checked: PNG, JPEG or WebP by its first bytes, never SVG nor
/// another file named as a picture, within a size and a number of pixels.
/// </summary>
[TestClass]
public sealed class BrandingImageCheckTests
{
    [TestMethod]
    public void PngJpegAndWebPAreRecognisedByTheirFirstBytes()
    {
        var jpeg = File.ReadAllBytes(TestSamples.PathOf("grey-64x48.jpg"));

        Assert.AreEqual(BrandingImageFormat.Png, Check(BrandingImageKind.Logo, BrandingPictures.Png(64, 64)).Format);
        Assert.AreEqual(BrandingImageFormat.Jpeg, Check(BrandingImageKind.Logo, jpeg).Format);
        Assert.AreEqual(
            BrandingImageFormat.WebP,
            Check(BrandingImageKind.Background, BrandingPictures.WebP(800, 600)).Format
        );
    }

    [TestMethod]
    [DataRow("<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>", "SVG pictures")]
    [DataRow("\uFEFF  <?xml version=\"1.0\"?><svg/>", "SVG pictures")]
    [DataRow("<html><body>hello</body></html>", "SVG pictures")]
    [DataRow("GIF89a\u0001\u0000\u0001\u0000", "Only PNG, JPEG and WebP")]
    [DataRow("just some text that is not a picture", "Only PNG, JPEG and WebP")]
    public void MarkupAndOtherFilesAreRefused(string content, string problem)
    {
        var (format, message) = Check(BrandingImageKind.Logo, Encoding.UTF8.GetBytes(content));

        Assert.IsNull(format);
        StringAssert.StartsWith(message, problem);
    }

    [TestMethod]
    public void AFileTooLargeOrWithTooManyPixelsIsRefused()
    {
        var heavy = BrandingPictures.Png(64, 64, BrandingImageCheck.MaxLogoBytes + 1);
        var wide = BrandingPictures.Png(4096, 4096);
        var tall = BrandingPictures.Png(100, BrandingImageCheck.MaxSide + 1);
        var huge = BrandingPictures.WebP(10000, 10000);

        StringAssert.StartsWith(Check(BrandingImageKind.Logo, heavy).Problem, "The picture is too large: 1 MB");
        StringAssert.StartsWith(Check(BrandingImageKind.Logo, wide).Problem, "The picture is too large: 4096 × 4096");
        Assert.IsNull(Check(BrandingImageKind.Background, wide).Problem, "a background may have more pixels");
        Assert.IsNotNull(Check(BrandingImageKind.Background, tall).Problem);
        Assert.IsNotNull(Check(BrandingImageKind.Background, huge).Problem);
    }

    [TestMethod]
    public void APictureWhoseSizeCantBeReadIsRefused()
    {
        var empty = Check(BrandingImageKind.Logo, []);
        var noHeader = Check(BrandingImageKind.Logo, BrandingPictures.Png(0, 0));
        var cut = Check(BrandingImageKind.Logo, [0xFF, 0xD8, 0xFF, 0xE0]);

        Assert.AreEqual("The file is empty.", empty.Problem);
        StringAssert.StartsWith(noHeader.Problem, "The picture's size can't be read");
        StringAssert.StartsWith(cut.Problem, "The picture's size can't be read");
    }

    private static (BrandingImageFormat? Format, string? Problem) Check(BrandingImageKind kind, byte[] content) =>
        BrandingImageCheck.Check(kind, content);
}
