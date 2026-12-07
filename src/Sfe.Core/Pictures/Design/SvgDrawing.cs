namespace Otools.Net.Sfe.Core.Pictures.Design;

/// <summary>An SVG drawing cleaned to be drawn (<see cref="SvgCleaner"/>) and the size it is drawn at.</summary>
/// <param name="Svg">The cleaned drawing, UTF-8.</param>
/// <param name="Width">Pixels across.</param>
/// <param name="Height">Pixels down.</param>
internal sealed record SvgDrawing(byte[] Svg, int Width, int Height)
{
    /// <summary>
    /// The drawing as ffmpeg's input: read from its standard input by the SVG reader and drawn by librsvg at the size
    /// given (librsvg, not the drawing, decides how large the picture is). Its length is given too: without a parser
    /// for SVG, ffmpeg's pipe reader would cut it into 4 KB pieces.
    /// </summary>
    public PictureSource Source() =>
        new(
            PictureSource.PipeInput(
                "svg_pipe",
                "-frame_size",
                Svg.Length.ToString(System.Globalization.CultureInfo.InvariantCulture),
                "-c:v",
                "librsvg",
                "-width",
                Width.ToString(System.Globalization.CultureInfo.InvariantCulture),
                "-height",
                Height.ToString(System.Globalization.CultureInfo.InvariantCulture),
                "-keep_ar",
                "0"
            ),
            [],
            (input, cancellationToken) => input.WriteAsync(Svg, cancellationToken).AsTask(),
            new Indexing.PixelSize(Width, Height)
        );
}
