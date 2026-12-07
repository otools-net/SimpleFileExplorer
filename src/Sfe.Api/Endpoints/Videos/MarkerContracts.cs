using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Api.Endpoints.Videos;

/// <summary>A marker of a video, as the player shows it.</summary>
/// <param name="Id">Names it to change or remove it.</param>
/// <param name="Seconds">Seconds from the start of the video.</param>
/// <param name="Label">Its name; null when it has none.</param>
/// <param name="Shared">Everyone who sees the video sees it (false: the caller's own).</param>
/// <param name="Editable">The caller may rename, move and remove it.</param>
public sealed record MarkerView(int Id, double Seconds, string? Label, bool Shared, bool Editable)
{
    internal static MarkerView Of(VideoMarker marker, bool editable) =>
        new(marker.Id, marker.Seconds, marker.Label, marker.UserId is null, editable);
}

/// <summary>A new marker.</summary>
/// <param name="Path">The video, relative to the library root.</param>
/// <param name="Seconds">Seconds from the start of the video, 0 or more.</param>
/// <param name="Label">Its name, at most 100 characters; empty or missing for none.</param>
/// <param name="Shared">For everyone who sees the video (needs <c>files.markers</c>); false or missing: the caller's
/// own (needs <c>account.playback</c>).</param>
public sealed record MarkerInput(string? Path, double? Seconds, string? Label, bool? Shared);

/// <summary>A change of a marker: what is given changes, what is missing stays.</summary>
/// <param name="Seconds">Its new time, in seconds from the start.</param>
/// <param name="Label">Its new name; an empty one takes the name away.</param>
public sealed record MarkerUpdate(double? Seconds, string? Label);
