using System.Globalization;

namespace Otools.Net.Sfe.Core.Thumbnails;

/// <summary>
/// ffmpeg's arguments for the thumbnail of an audio file (agents/docs/features/audio-thumbnails.md): the picture
/// attached to it (an album cover: ID3 APIC, FLAC and Vorbis pictures, MP4 <c>covr</c>, which ffmpeg shows as a video
/// stream), else a picture of its waveform, light blue on a dark grey, as wide as the thumbnails.
/// </summary>
internal static class AudioThumbnails
{
    /// <summary>The waveform's colour: light enough on the dark background in both themes.</summary>
    private const string WaveColour = "0x8ab4f8";

    private const string BackgroundColour = "0x1f2430";

    /// <summary>The cover, scaled to <paramref name="width"/> at most; ffmpeg fails when the file has none.</summary>
    /// <param name="input">The file as ffmpeg's input (<see cref="Ffmpeg.LibraryInputAsync"/>).</param>
    /// <param name="width">The thumbnails' width.</param>
    public static IReadOnlyList<string> Cover(IReadOnlyList<string> input, int width) =>
        [
            "-hide_banner",
            "-loglevel",
            "error",
            "-nostdin",
            .. input,
            "-map",
            "0:v:0",
            "-frames:v",
            "1",
            "-vf",
            $"scale='min({width},iw)':-2",
            "-q:v",
            "5",
            "-f",
            "image2",
            "-c:v",
            "mjpeg",
            "pipe:1",
        ];

    /// <summary>
    /// The waveform of the first audio stream, mixed to one channel, its amplitude on a square-root scale (quiet
    /// recordings still show), across the middle of a square <paramref name="width"/> pixels wide: square as most
    /// covers are, so that a listing of songs keeps its layout as their thumbnails arrive (the client takes an audio
    /// file's tile as square before).
    /// </summary>
    /// <param name="input">The file as ffmpeg's input (<see cref="Ffmpeg.LibraryInputAsync"/>).</param>
    /// <param name="width">The thumbnails' width.</param>
    public static IReadOnlyList<string> Waveform(IReadOnlyList<string> input, int width)
    {
        var wave = Math.Max(1, width * 3 / 5);
        var graph = string.Create(
            CultureInfo.InvariantCulture,
            $"[0:a:0]aformat=channel_layouts=mono,showwavespic=s={width}x{wave}:colors={WaveColour}:scale=sqrt[wave];"
                + $"color=c={BackgroundColour}:s={width}x{width}[ground];"
                + $"[ground][wave]overlay=x=0:y={(width - wave) / 2}:format=auto:shortest=1"
        );
        return
        [
            "-hide_banner",
            "-loglevel",
            "error",
            "-nostdin",
            .. input,
            "-filter_complex",
            graph,
            "-frames:v",
            "1",
            "-q:v",
            "5",
            "-f",
            "image2",
            "-c:v",
            "mjpeg",
            "pipe:1",
        ];
    }
}
