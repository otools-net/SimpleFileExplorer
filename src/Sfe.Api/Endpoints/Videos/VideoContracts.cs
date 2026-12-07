using Otools.Net.Sfe.Core.Videos;

namespace Otools.Net.Sfe.Api.Endpoints.Videos;

/// <summary>What a player offers for a video besides its pictures: chapters, sound and subtitle tracks.</summary>
/// <param name="Duration">Seconds, as ffmpeg reads it; null when unknown.</param>
/// <param name="Chapters">The video's chapters, in order.</param>
/// <param name="Audio">Its sound tracks; choosing one plays the server's conversion
/// (<c>streaming/play?audio=</c>).</param>
/// <param name="Subtitles">Its subtitle tracks; those with <c>text</c> are given as WebVTT by
/// <c>videos/subtitles</c>.</param>
/// <param name="SubtitleFiles">Subtitle files beside the video under its name (<c>Film.srt</c>, <c>Film.vtt</c>)
/// that the caller may open, as library paths.</param>
public sealed record VideoDetails(
    double? Duration,
    IReadOnlyList<VideoChapter> Chapters,
    IReadOnlyList<AudioTrack> Audio,
    IReadOnlyList<SubtitleTrack> Subtitles,
    IReadOnlyList<string> SubtitleFiles
);
