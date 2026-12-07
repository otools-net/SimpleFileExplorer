namespace Otools.Net.Sfe.Core.Streaming;

/// <summary>
/// A video ready to be converted (<see cref="VideoStreamer.TryBegin"/>): run it with
/// <see cref="VideoStreamer.RunAsync"/>.
/// </summary>
/// <param name="FullPath">The video file.</param>
/// <param name="Start">Position in the video (seconds) the conversion starts from.</param>
/// <param name="Transcoded">The pictures are encoded again (false: H.264 copied).</param>
/// <param name="Lease">Its place among the streams running; disposed when it ends.</param>
/// <param name="Cached">A connection's file in the connections' cache, held until the stream ends; null for a file
/// of the library.</param>
/// <param name="Audio">The sound track played, counted among the sound tracks from 0.</param>
public sealed record VideoStream(
    string FullPath,
    double Start,
    bool Transcoded,
    VideoStreams.Lease Lease,
    Connections.Previews.CachedContent? Cached = null,
    int Audio = 0
);
