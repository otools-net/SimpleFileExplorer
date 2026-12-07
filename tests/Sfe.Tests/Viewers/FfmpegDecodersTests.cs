using Otools.Net.Sfe.Core.Thumbnails;

namespace Otools.Net.Sfe.Tests.Viewers;

/// <summary>The decoders of ffmpeg are read from <c>ffmpeg -decoders</c> (SVG drawings need librsvg).</summary>
[TestClass]
public sealed class FfmpegDecodersTests
{
    [TestMethod]
    public void TheNamesAfterTheDashesAreRead()
    {
        const string Output = """
            Decoders:
             V..... = Video
             A..... = Audio
             ------
             VF...D psd                  Photoshop PSD file
             V....D librsvg              Librsvg rasterizer (codec svg)
             A....D mp3float             MP3 (MPEG audio layer 3)
            """;

        var names = FfmpegDecoders.Parse(Output.Replace("\r\n", "\n"));

        CollectionAssert.AreEquivalent(new[] { "psd", "librsvg", "mp3float" }, names.ToList());
    }
}
