namespace Otools.Net.Sfe.Core.Videos;

/// <summary>A marker's time and name, as given to add or change it (<see cref="VideoMarkerService"/>).</summary>
/// <param name="Seconds">Seconds from the start of the video; null keeps it as it is.</param>
/// <param name="Label">Its name, trimmed; null for none.</param>
/// <param name="RenameTo">The change sets <paramref name="Label"/> (false keeps the name as it is).</param>
public sealed record MarkerChange(double? Seconds, string? Label, bool RenameTo = true);
