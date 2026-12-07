using Otools.Net.Sfe.Core.Branding;

namespace Otools.Net.Sfe.Tests.Branding;

/// <summary>
/// The shade of the accent colour each theme uses: the colour itself when it stands out from the theme's surface by
/// 3:1, else the first lighter (dark theme) or darker (light theme) shade that does. The client's
/// <c>accent-shades.spec.ts</c> checks the same colours: the two computations must agree.
/// </summary>
[TestClass]
public sealed class AccentShadesTests
{
    [TestMethod]
    [DataRow("#f5b544", "#f5b544", "#000000", false, "#ba8a34", "#000000", true)]
    [DataRow("#1a237e", "#5a61a2", "#ffffff", true, "#1a237e", "#ffffff", false)]
    [DataRow("#2f6fe0", "#2f6fe0", "#ffffff", false, "#2f6fe0", "#ffffff", false)]
    [DataRow("#ffff00", "#ffff00", "#000000", false, "#999900", "#000000", true)]
    [DataRow("#000000", "#666666", "#ffffff", true, "#000000", "#ffffff", false)]
    [DataRow("#ffffff", "#ffffff", "#000000", false, "#949494", "#000000", true)]
    public void EachThemeGetsAShadeThatStandsOut(
        string chosen,
        string dark,
        string darkText,
        bool darkAdjusted,
        string light,
        string lightText,
        bool lightAdjusted
    )
    {
        var shades = AccentShades.Of(chosen)!;

        Assert.AreEqual(chosen, shades.Chosen);
        Assert.AreEqual(
            (dark, darkText, darkAdjusted),
            (shades.Dark.Color, shades.Dark.TextColor, shades.Dark.Adjusted)
        );
        Assert.AreEqual(
            (light, lightText, lightAdjusted),
            (shades.Light.Color, shades.Light.TextColor, shades.Light.Adjusted)
        );
        Assert.IsGreaterThanOrEqualTo(AccentShades.MinimumContrast, shades.Dark.Ratio);
        Assert.IsGreaterThanOrEqualTo(AccentShades.MinimumContrast, shades.Light.Ratio);
    }

    [TestMethod]
    public void AShadeIsTheFirstThatStandsOutNotAFartherOne()
    {
        var light = AccentShades.Of("#f5b544")!.Light;

        // One step less dark than the shade chosen (2 % of the way to black) is under 3:1.
        var before = RgbColor.Parse("#f5b544")!.Value.Towards(RgbColor.Black, (12 - 1) / 50.0);

        Assert.AreEqual("#ba8a34", light.Color);
        Assert.IsLessThan(AccentShades.MinimumContrast, RgbColor.Contrast(before, AccentShades.LightSurface));
    }

    [TestMethod]
    public void OnlyColoursWrittenWithAHashAndHexadecimalDigitsAreRead()
    {
        Assert.AreEqual("#aabbcc", RgbColor.Parse("#ABC")?.ToString());
        Assert.AreEqual("#2f6fe0", RgbColor.Parse(" #2F6FE0 ")?.ToString());
        foreach (var text in new[] { null, "", "red", "2f6fe0", "#2f6fe", "#12345g", "#2f6fe0;}", "rgb(1,2,3)" })
            Assert.IsNull(RgbColor.Parse(text), text);
        Assert.IsNull(AccentShades.Of(null));
    }

    [TestMethod]
    public void ContrastIsWcagsRatio()
    {
        Assert.AreEqual(21, RgbColor.Contrast(RgbColor.Black, RgbColor.White), 1e-9);
        Assert.AreEqual(1, RgbColor.Contrast(RgbColor.White, RgbColor.White), 1e-9);
        Assert.AreEqual(4.48, RgbColor.Contrast(RgbColor.Parse("#777777")!.Value, RgbColor.White), 0.01);
    }
}
