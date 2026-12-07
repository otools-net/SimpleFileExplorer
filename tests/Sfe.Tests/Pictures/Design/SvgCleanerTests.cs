using System.Text;
using Otools.Net.Sfe.Core.Pictures.Design;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Pictures.Design;

/// <summary>
/// SVG drawings are cleaned before ffmpeg draws them: nothing that runs or reaches outside the drawing is left, the
/// drawing itself is kept, sized for its thumbnail on white; files SFE won't draw give nothing.
/// </summary>
[TestClass]
public sealed class SvgCleanerTests
{
    [TestMethod]
    public void NothingThatRunsOrReachesOutsideTheDrawingIsLeft()
    {
        var drawing = SvgCleaner.Clean(File.ReadAllBytes(TestSamples.FormatOf("drawing.svg")));

        Assert.IsNotNull(drawing);
        var svg = Encoding.UTF8.GetString(drawing.Svg);
        foreach (
            var gone in new[]
            {
                "script",
                "onload",
                "example.invalid",
                "file:",
                "secret.png",
                "other.svg",
                "foreignObject",
                "xml-stylesheet",
                "@import",
            }
        )
        {
            Assert.DoesNotContain(gone, svg, StringComparison.OrdinalIgnoreCase);
        }

        StringAssert.Contains(svg, ".sun { fill: #ff0000; }", "a style sheet reaching nothing is kept");
        StringAssert.Contains(svg, "<circle class=\"sun\"");
        StringAssert.Contains(svg, "<rect class=\"sea\"");
    }

    [TestMethod]
    public void TheDrawingIsSizedForItsThumbnailOnWhite()
    {
        var drawing = SvgCleaner.Clean(File.ReadAllBytes(TestSamples.FormatOf("drawing.svg")))!;

        Assert.AreEqual((1024, 512), (drawing.Width, drawing.Height));
        var svg = Encoding.UTF8.GetString(drawing.Svg);
        StringAssert.Contains(svg, "width=\"1024\" height=\"512\" viewBox=\"0 0 200 100\"");
        StringAssert.Contains(svg, "<rect x=\"0\" y=\"0\" width=\"200\" height=\"100\" fill=\"#fff\"");
    }

    [TestMethod]
    [DataRow("""<svg xmlns="http://www.w3.org/2000/svg" width="10cm" height="5cm"/>""", 1024, 512)]
    [DataRow("""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0,0,30,90" width="100%"/>""", 341, 1024)]
    [DataRow("""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1000 1"/>""", 1024, 128)]
    [DataRow("""<svg xmlns="http://www.w3.org/2000/svg"/>""", 1024, 1024)]
    public void TheSizeComesFromTheViewBoxElseTheLengths(string svg, int width, int height)
    {
        var drawing = SvgCleaner.Clean(Encoding.UTF8.GetBytes(svg));

        Assert.AreEqual((width, height), (drawing!.Width, drawing.Height));
    }

    [TestMethod]
    [DataRow("""<html><svg xmlns="http://www.w3.org/2000/svg"/></html>""", "not an SVG drawing")]
    [DataRow("""<svg/>""", "not in the SVG namespace")]
    [DataRow(
        """<!DOCTYPE svg [<!ENTITY a "aaaaaaaaaa">]><svg xmlns="http://www.w3.org/2000/svg"><text>&a;</text></svg>""",
        "entities of a DTD are never expanded"
    )]
    [DataRow("""<svg xmlns="http://www.w3.org/2000/svg"><g>""", "cut short")]
    public void FilesSfeWontDrawGiveNothing(string svg, string why)
    {
        Assert.IsNull(SvgCleaner.Clean(Encoding.UTF8.GetBytes(svg)), why);
    }

    [TestMethod]
    public void TooManyElementsOrUsesGiveNothing()
    {
        var uses = string.Concat(Enumerable.Repeat("<use href=\"#a\"/>", 5_001));
        var many = string.Concat(Enumerable.Repeat("<g/>", 50_001));

        Assert.IsNull(SvgCleaner.Clean(Encoding.UTF8.GetBytes(Drawing($"<g id=\"a\"/>{uses}"))));
        Assert.IsNull(SvgCleaner.Clean(Encoding.UTF8.GetBytes(Drawing(many))));
    }

    [TestMethod]
    public void EmbeddedPicturesAndReferencesInsideTheDrawingAreKept()
    {
        var svg = Drawing(
            """
            <defs><linearGradient id="g"/></defs>
            <rect fill="url(#g)" style="stroke: url('#g')"/>
            <image href="data:image/png;base64,iVBORw0KGgo="/>
            <image href="data:text/html;base64,PHNjcmlwdD4="/>
            <rect style="fill: url(http://example.invalid/x)"/>
            <rect style="fill: u\72l(http://example.invalid/x)"/>
            <a href="https://example.invalid/"><circle r="1"/></a>
            """
        );

        var cleaned = Encoding.UTF8.GetString(SvgCleaner.Clean(Encoding.UTF8.GetBytes(svg))!.Svg);

        StringAssert.Contains(cleaned, "fill=\"url(#g)\"");
        StringAssert.Contains(cleaned, "style=\"stroke: url('#g')\"");
        StringAssert.Contains(cleaned, "data:image/png;base64");
        Assert.DoesNotContain("data:text/html", cleaned);
        Assert.DoesNotContain("example.invalid", cleaned);
        StringAssert.Contains(cleaned, "<circle r=\"1\"", "a link's content is kept, without its address");
    }

    private static string Drawing(string content) =>
        $"""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 10 10">{content}</svg>""";
}
