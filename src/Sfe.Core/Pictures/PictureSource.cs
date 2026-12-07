using Otools.Net.Sfe.Core.Indexing;

namespace Otools.Net.Sfe.Core.Pictures;

/// <summary>
/// A HEIC or RAW picture as ffmpeg's input: what SFE took out of the file (HEVC pictures, a JPEG preview) written to
/// ffmpeg's standard input, read by the reader named in <see cref="Input"/>, then the filters putting it together
/// and turning it. ffmpeg never opens the file itself.
/// </summary>
/// <param name="Input">ffmpeg's input arguments (<c>-f hevc -i pipe:0</c>…).</param>
/// <param name="Filters">The filters to apply first (grid, turns), in order; empty when none.</param>
/// <param name="FeedAsync">Writes what ffmpeg reads to its standard input.</param>
/// <param name="Shown">The picture's size as shown.</param>
public sealed record PictureSource(
    IReadOnlyList<string> Input,
    IReadOnlyList<string> Filters,
    Func<Stream, CancellationToken, Task> FeedAsync,
    PixelSize Shown
)
{
    /// <summary>
    /// ffmpeg's input for a stream of <paramref name="format"/> on its standard input (no other protocol), its own
    /// rotation metadata ignored: <see cref="Filters"/> turn it. <paramref name="options"/> go before the input
    /// (a raw picture's size, a decoder's options).
    /// </summary>
    internal static IReadOnlyList<string> PipeInput(string format, params IReadOnlyList<string> options) =>
        ["-noautorotate", "-protocol_whitelist", "pipe", "-f", format, .. options, "-i", "pipe:0"];

    /// <summary>
    /// A picture SFE holds in memory (a preview taken out of a file), read by ffmpeg's <paramref name="format"/>.
    /// </summary>
    internal static PictureSource Of(byte[] bytes, string format, params IReadOnlyList<string> options) =>
        new(
            PipeInput(format, options),
            [],
            (input, cancellationToken) => input.WriteAsync(bytes, cancellationToken).AsTask(),
            PixelSize.Unknown
        );

    /// <summary><see cref="Filters"/> followed by <paramref name="more"/>, as one <c>-vf</c> value.</summary>
    public string FilterChain(string more) => string.Join(',', [.. Filters, more]);
}
