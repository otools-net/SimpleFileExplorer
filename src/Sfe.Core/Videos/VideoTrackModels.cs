namespace Otools.Net.Sfe.Core.Videos;

/// <summary>
/// What a video holds besides its pictures, as ffmpeg describes it (<see cref="VideoTracksParser"/>).
/// </summary>
/// <param name="Duration">Seconds; null when the container doesn't say.</param>
/// <param name="Chapters">In the file's order, at most <see cref="VideoTracksParser.MaxChapters"/>.</param>
/// <param name="Audio">The sound tracks, at most <see cref="VideoTracksParser.MaxTracks"/>.</param>
/// <param name="Subtitles">The subtitle tracks, at most <see cref="VideoTracksParser.MaxTracks"/>.</param>
public sealed record VideoTracks(
    double? Duration,
    IReadOnlyList<VideoChapter> Chapters,
    IReadOnlyList<AudioTrack> Audio,
    IReadOnlyList<SubtitleTrack> Subtitles
)
{
    /// <summary>Nothing known: ffmpeg is missing, or could not read the file.</summary>
    public static VideoTracks None { get; } = new(null, [], [], []);
}

/// <summary>A chapter of a video.</summary>
/// <param name="Start">Seconds from the start of the video.</param>
/// <param name="End">Seconds; the next chapter's start, usually.</param>
/// <param name="Title">Its name, when the file gives one.</param>
public sealed record VideoChapter(double Start, double End, string? Title);

/// <summary>A sound track of a video.</summary>
/// <param name="Index">Its place among the sound tracks, from 0 (ffmpeg's <c>0:a:N</c>).</param>
/// <param name="Codec">ffmpeg's name of its format (<c>aac</c>, <c>ac3</c>…).</param>
/// <param name="Language">Its language code (<c>eng</c>, <c>fre</c>…), null when unknown.</param>
/// <param name="Title">Its name, when the file gives one ("Commentary").</param>
/// <param name="Channels">ffmpeg's name of its channels (<c>stereo</c>, <c>5.1(side)</c>…), when known.</param>
/// <param name="Default">The file says to play it first.</param>
public sealed record AudioTrack(
    int Index,
    string Codec,
    string? Language,
    string? Title,
    string? Channels,
    bool Default
);

/// <summary>A subtitle track of a video.</summary>
/// <param name="Index">Its place among the subtitle tracks, from 0 (ffmpeg's <c>0:s:N</c>).</param>
/// <param name="Codec">ffmpeg's name of its format (<c>subrip</c>, <c>ass</c>, <c>hdmv_pgs_subtitle</c>…).</param>
/// <param name="Language">Its language code, null when unknown.</param>
/// <param name="Title">Its name, when the file gives one.</param>
/// <param name="Default">The file says to show it.</param>
/// <param name="Forced">Only the lines in another language than the film's (signs, a foreign scene).</param>
/// <param name="Text">Made of text, so it can be turned into WebVTT; false for pictures (DVD, Blu-ray).</param>
public sealed record SubtitleTrack(
    int Index,
    string Codec,
    string? Language,
    string? Title,
    bool Default,
    bool Forced,
    bool Text
);
