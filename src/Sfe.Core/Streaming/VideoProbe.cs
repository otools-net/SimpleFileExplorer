namespace Otools.Net.Sfe.Core.Streaming;

/// <summary>What ffmpeg tells about a video, to convert it.</summary>
/// <param name="Duration">Seconds; null when the container doesn't say.</param>
/// <param name="VideoCodec">The first picture stream's codec (<c>h264</c>, <c>hevc</c>...), null without
/// pictures.</param>
/// <param name="BrowserPictures">That stream is H.264 in a pixel format browsers play (8-bit 4:2:0), so it can be
/// copied.</param>
/// <param name="AudioCodec">The first sound stream's codec (<c>aac</c>, <c>ac3</c>...), null without sound.</param>
/// <param name="AudioCodecs">Every sound stream's codec, in order (at most <see cref="MaxAudioTracks"/>); null when
/// only the first is known.</param>
public sealed record VideoProbe(
    double? Duration,
    string? VideoCodec,
    bool BrowserPictures,
    string? AudioCodec,
    IReadOnlyList<string>? AudioCodecs = null
)
{
    /// <summary>Sound tracks whose codec is kept.</summary>
    public const int MaxAudioTracks = 32;

    /// <summary>How many sound tracks the video has (as far as kept).</summary>
    public int AudioCount => AudioCodecs?.Count ?? (AudioCodec is null ? 0 : 1);

    /// <summary>The codec of sound track <paramref name="audio"/> (from 0); null when there is no such track.</summary>
    public string? AudioCodecOf(int audio) =>
        AudioCodecs is { } codecs ? (audio >= 0 && audio < codecs.Count ? codecs[audio] : null)
        : audio == 0 ? AudioCodec
        : null;
}
