namespace Otools.Net.Sfe.Core.Streaming;

/// <summary>A stream asked of <see cref="VideoStreams.TryBegin"/>.</summary>
/// <param name="Client">The player asking (one player seeks by asking again); null when unknown.</param>
/// <param name="Path">The video, as listed.</param>
/// <param name="Viewer">Who watches, from where.</param>
/// <param name="Start">Where it starts, in seconds.</param>
/// <param name="Transcoded">Whether the pictures are converted (not only copied).</param>
public sealed record StreamStart(string? Client, string Path, StreamViewer Viewer, double Start, bool Transcoded);
