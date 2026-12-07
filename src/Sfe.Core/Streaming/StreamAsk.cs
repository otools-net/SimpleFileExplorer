namespace Otools.Net.Sfe.Core.Streaming;

/// <summary>What a conversion makes of a video (<see cref="VideoStreamer.Arguments"/>).</summary>
/// <param name="Start">Position in the video (seconds) the conversion starts from.</param>
/// <param name="Transcoded">The pictures are encoded again (false: H.264 copied).</param>
/// <param name="Audio">The sound track played, counted among the sound tracks from 0 (ffmpeg's <c>0:a:N</c>).</param>
public sealed record StreamAsk(double Start, bool Transcoded, int Audio = 0);
