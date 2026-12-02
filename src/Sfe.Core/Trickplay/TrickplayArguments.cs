using Otools.Net.Sfe.Core.Options.Viewing;

namespace Otools.Net.Sfe.Core.Trickplay;

/// <summary>The ffmpeg command lines of <see cref="TrickplayService"/>: frames, sheets, fingerprint.</summary>
internal static class TrickplayArguments
{
    /// <summary>The frames of a video, one picture each, into <paramref name="frames"/>.</summary>
    /// <param name="settings">The trickplay settings: interval, frame width.</param>
    /// <param name="input">The video's input arguments (<see cref="Thumbnails.Ffmpeg.LibraryInputAsync"/>).</param>
    /// <param name="frames">The folder the frames go into.</param>
    public static List<string> Extract(TrickplayOptions settings, IEnumerable<string> input, string frames)
    {
        List<string> extract = ["-hide_banner", "-loglevel", "error", "-nostdin"];
        if (settings.KeyFramesOnly)
            extract.AddRange(["-skip_frame", "nokey"]);
        // round=up: frame n is the picture at n × interval (the default rounding would take it half an interval
        // early).
        extract.AddRange(input);
        extract.AddRange([
            "-an",
            "-sn",
            "-dn",
            "-vf",
            $"fps=1/{settings.IntervalSeconds}:round=up,scale='min({settings.Width},iw)':-2",
            "-q:v",
            "5",
            Path.Combine(frames, "%05d.jpg"),
        ]);
        return extract;
    }

    /// <summary>The frames in <paramref name="frames"/> tiled on sheets <c>0.jpg</c>, <c>1.jpg</c>… of
    /// <paramref name="folder"/>.</summary>
    public static List<string> Tile(TrickplayOptions settings, string frames, string folder) =>
        [
            "-hide_banner",
            "-loglevel",
            "error",
            "-nostdin",
            "-framerate",
            "1",
            "-i",
            Path.Combine(frames, "%05d.jpg"),
            "-vf",
            $"tile={settings.Columns}x{settings.Rows}",
            "-q:v",
            "5",
            "-start_number",
            "0",
            Path.Combine(folder, "%d.jpg"),
        ];

    /// <summary>
    /// The sheets of <paramref name="folder"/> cut back into frames, each shrunk to the grey pixels of
    /// <see cref="VideoFingerprint"/>, written raw to the output.
    /// </summary>
    public static List<string> Fingerprint(string folder, TrickplayManifest manifest) =>
        [
            "-hide_banner",
            "-loglevel",
            "error",
            "-nostdin",
            "-start_number",
            "0",
            "-i",
            Path.Combine(folder, "%d.jpg"),
            "-vf",
            $"format=gray,untile={manifest.Columns}x{manifest.Rows},"
                + $"scale={VideoFingerprint.PixelWidth}:{VideoFingerprint.PixelHeight}:flags=area",
            "-frames:v",
            manifest.Count.ToString(),
            "-f",
            "rawvideo",
            "-pix_fmt",
            "gray",
            "pipe:1",
        ];
}
