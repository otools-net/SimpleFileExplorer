namespace Otools.Net.Sfe.Core.Trickplay;

/// <summary>A video the job finished with.</summary>
/// <param name="Path">The video, relative to the library root.</param>
/// <param name="Succeeded">Its trickplay was made.</param>
/// <param name="Error">Why there is no trickplay, when <paramref name="Succeeded"/> is false.</param>
/// <param name="Finished">When the job finished with it.</param>
/// <param name="Seconds">Time ffmpeg took.</param>
public sealed record TrickplayResult(
    string Path,
    bool Succeeded,
    string? Error,
    DateTimeOffset Finished,
    double Seconds
);
