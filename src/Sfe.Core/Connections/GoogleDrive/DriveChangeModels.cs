namespace Otools.Net.Sfe.Core.Connections.GoogleDrive;

// What Drive's changes and thumbnails answer, as far as SFE reads them (names as in the JSON, read by
// GoogleDriveApi.Json).

/// <summary>
/// A change (<c>changes</c> resource): a file's (<c>changeType</c> <c>file</c>) as it is now, or gone for this
/// account (<see cref="Removed"/>: deleted for good, or no longer shared with it); a shared drive's own changes are
/// <c>drive</c>.
/// </summary>
internal sealed record DriveChange(string? ChangeType, bool Removed, string? FileId, DriveFile? File);

/// <param name="Changes">The changes of the page.</param>
/// <param name="NextPageToken">Where the next page starts; null on the last.</param>
/// <param name="NewStartPageToken">On the last page: where to ask from next time.</param>
internal sealed record DriveChangeList(List<DriveChange>? Changes, string? NextPageToken, string? NewStartPageToken);

internal sealed record DriveStartPageToken(string? StartPageToken);

/// <summary>What Drive tells of a file for its thumbnail: a short-lived link, and its size and length.</summary>
internal sealed record DriveThumbnailFile(
    string Id,
    bool HasThumbnail = false,
    string? ThumbnailLink = null,
    DriveImageMedia? ImageMediaMetadata = null,
    DriveVideoMedia? VideoMediaMetadata = null
);

/// <param name="Width">Width in pixels, as stored.</param>
/// <param name="Height">Height in pixels, as stored.</param>
/// <param name="Rotation">Quarter turns clockwise from the picture as stored.</param>
internal sealed record DriveImageMedia(int? Width, int? Height, int? Rotation);

internal sealed record DriveVideoMedia(int? Width, int? Height, long? DurationMillis);

/// <summary>A shared drive's page token in SFE's change cursor (<see cref="DriveChangeCursor"/>).</summary>
/// <param name="Token">Where the shared drive's changes go on from.</param>
/// <param name="Name">The shared drive's name as shown when the cursor was taken.</param>
internal sealed record DriveCorpusToken(string Token, string Name);
