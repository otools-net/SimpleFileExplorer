namespace Otools.Net.Sfe.Api.Endpoints.Viewers;

/// <param name="Version">The picture's version (also the ETag): what saving over it will say it changes.</param>
/// <param name="Overwrite">The caller may save over it: <c>files.edit</c> at its folder and the rule of move/copy's
/// Replace, and a JPEG, PNG or WebP file (the formats the editor writes).</param>
/// <param name="Permanent">The space deletes for good: no previous version is kept in the trash.</param>
/// <param name="CopyPlaces">Where a copy may go (<c>place</c> of <c>POST /editor/images</c>).</param>
public sealed record EditedImageAccess(
    string Version,
    bool Overwrite,
    bool Permanent,
    EditedImageCopyPlaces CopyPlaces
);

/// <summary>Where the caller may save a copy of the edited picture.</summary>
/// <param name="OutputFolder">The folder a copy goes to with <c>place=output</c> (the folder for edited pictures,
/// under the original's folders); null when it is the original's own folder (the setting is empty, or the picture is
/// already in it): then there is one place.</param>
/// <param name="Output">The caller may add files there (<c>files.edit</c>, a folder SFE writes to).</param>
/// <param name="Beside">The caller may add files next to the original (<c>place=beside</c>).</param>
public sealed record EditedImageCopyPlaces(string? OutputFolder, bool Output, bool Beside);

/// <summary>The picture saved over: its size in pixels and bytes, its new version (also the ETag) and time.</summary>
/// <param name="Path">The picture (root-relative).</param>
/// <param name="Width">Its width in pixels.</param>
/// <param name="Height">Its height in pixels.</param>
/// <param name="Size">Its size in bytes.</param>
/// <param name="Version">Its new version (also the ETag).</param>
/// <param name="Modified">Its last modification time (UTC).</param>
/// <param name="TrashId">The previous version's trash entry, when this save kept one.</param>
public sealed record SavedImage(
    string Path,
    int Width,
    int Height,
    long Size,
    string Version,
    DateTime Modified,
    int? TrashId
);
