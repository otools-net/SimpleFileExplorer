using System.Globalization;
using System.Text.RegularExpressions;
using Otools.Net.Sfe.Core.Indexing;

namespace Otools.Net.Sfe.Core.Videos;

/// <summary>
/// Reads the chapters and the sound and subtitle tracks of a video from ffmpeg's description of it (<c>ffmpeg -i</c>,
/// <see cref="MediaDimensions.ProbeAsync(string, CancellationToken)"/>): its <c>Chapter #0:n</c> and
/// <c>Stream #0:n(lang): Audio|Subtitle</c> lines, and the <c>title</c> under each.
/// </summary>
public static partial class VideoTracksParser
{
    /// <summary>Chapters kept: a DVD has a few dozen; a file listing thousands is broken.</summary>
    public const int MaxChapters = 500;

    /// <summary>Tracks of each kind kept.</summary>
    public const int MaxTracks = 32;

    /// <summary>Characters kept of a chapter's or track's name.</summary>
    public const int MaxTitleLength = 120;

    /// <summary>Subtitle formats made of text, which ffmpeg turns into WebVTT; the others are pictures.</summary>
    private static readonly HashSet<string> TextSubtitles =
    [
        "subrip",
        "srt",
        "ass",
        "ssa",
        "webvtt",
        "mov_text",
        "text",
        "subviewer",
        "subviewer1",
        "microdvd",
        "sami",
        "realtext",
        "stl",
        "jacosub",
        "mpl2",
        "pjs",
        "vplayer",
    ];

    /// <summary>The video's chapters and tracks, from ffmpeg's description of it.</summary>
    public static VideoTracks Parse(string output)
    {
        var duration = MediaDimensions.ParseDuration(output);
        var parts = new Parts();
        Part? current = null;
        foreach (var raw in output.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (ChapterLine().Match(line) is { Success: true } chapter)
                current = parts.AddChapter(chapter);
            else if (StreamLine().Match(line) is { Success: true } stream)
                current = parts.AddStream(stream);
            else if (InputLine().IsMatch(line))
                current = null;
            else if (current is not null && current.Title is null && TitleLine().Match(line) is { Success: true } title)
                current.Title = Clip(title.Groups["title"].Value);
        }

        return new VideoTracks(
            duration > 0 ? duration : null,
            [.. parts.Chapters.Select(c => new VideoChapter(c.Start, c.End, c.Title))],
            [.. parts.Audio.Select(ToAudio)],
            [.. parts.Subtitles.Select(ToSubtitle)]
        );
    }

    private static AudioTrack ToAudio(Part part) =>
        new(part.Index, part.Codec, part.Language, part.Title, Channels(part.Details), part.Default);

    private static SubtitleTrack ToSubtitle(Part part) =>
        new(
            part.Index,
            part.Codec,
            part.Language,
            part.Title,
            part.Default,
            part.Details.Contains("(forced)", StringComparison.Ordinal),
            TextSubtitles.Contains(part.Codec)
        );

    /// <summary>"aac (LC), 48000 Hz, 5.1(side), fltp, 384 kb/s": the part after the sampling rate.</summary>
    private static string? Channels(string details)
    {
        var items = details.Split(", ");
        var rate = Array.FindIndex(items, i => i.EndsWith(" Hz", StringComparison.Ordinal));
        return rate >= 0 && rate + 1 < items.Length ? Clip(items[rate + 1].Trim()) : null;
    }

    private static string? Clip(string text)
    {
        var trimmed = text.Trim();
        if (trimmed.Length == 0)
            return null;
        return trimmed.Length <= MaxTitleLength ? trimmed : trimmed[..MaxTitleLength];
    }

    private static double Seconds(string value) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
        && double.IsFinite(seconds)
            ? Math.Max(0, Math.Round(seconds, 3))
            : 0;

    [GeneratedRegex(@"^\s*Chapter #0:\d+: start (?<start>-?[\d.]+), end (?<end>-?[\d.]+)")]
    private static partial Regex ChapterLine();

    /// <summary>
    /// <c>Stream #0:1(eng): Audio: ac3, …</c>; a transport stream adds its id (<c>#0:1[0x1100](eng)</c>), some
    /// versions after the language.
    /// </summary>
    [GeneratedRegex(
        @"^\s*Stream #0:\d+(?:\[0x[0-9a-fA-F]+\])?(?:\((?<lang>[^)]*)\))?(?:\[0x[0-9a-fA-F]+\])?: "
            + @"(?<kind>\w+): (?<codec>\w+)(?<details>.*)$"
    )]
    private static partial Regex StreamLine();

    [GeneratedRegex(@"^\s*(?:Input|Output) #")]
    private static partial Regex InputLine();

    [GeneratedRegex(@"^\s+title\s*: (?<title>.*)$")]
    private static partial Regex TitleLine();

    /// <summary>A chapter or a track being read: its title comes on a later line.</summary>
    private sealed class Part
    {
        public int Index { get; init; }
        public string Codec { get; init; } = string.Empty;
        public string? Language { get; init; }
        public string Details { get; init; } = string.Empty;
        public bool Default { get; init; }
        public double Start { get; init; }
        public double End { get; init; }
        public string? Title { get; set; }
    }

    /// <summary>What was read so far, each list bounded.</summary>
    private sealed class Parts
    {
        public List<Part> Chapters { get; } = [];
        public List<Part> Audio { get; } = [];
        public List<Part> Subtitles { get; } = [];
        private int _audioSeen;
        private int _subtitlesSeen;

        public Part? AddChapter(Match chapter)
        {
            if (Chapters.Count >= MaxChapters)
                return null;
            var part = new Part
            {
                Start = Seconds(chapter.Groups["start"].Value),
                End = Seconds(chapter.Groups["end"].Value),
            };
            Chapters.Add(part);
            return part;
        }

        /// <summary>A sound or subtitle track (its index counts the tracks of its kind); null for the others.</summary>
        public Part? AddStream(Match stream)
        {
            var kind = stream.Groups["kind"].Value;
            var (list, index) = kind switch
            {
                "Audio" => (Audio, _audioSeen++),
                "Subtitle" => (Subtitles, _subtitlesSeen++),
                _ => (null, 0),
            };
            if (list is null || list.Count >= MaxTracks)
                return null;
            var details = stream.Groups["details"].Value;
            var language = stream.Groups["lang"].Value.Trim().ToLowerInvariant();
            var part = new Part
            {
                Index = index,
                Codec = stream.Groups["codec"].Value,
                Language = language is "" or "und" || language.Length > 16 ? null : language,
                Details = details,
                Default = details.Contains("(default)", StringComparison.Ordinal),
            };
            list.Add(part);
            return part;
        }
    }
}
