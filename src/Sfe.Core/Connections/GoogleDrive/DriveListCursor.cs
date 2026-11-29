namespace Otools.Net.Sfe.Core.Connections.GoogleDrive;

/// <summary>
/// The cursor of a folder's pages: Drive's page token, and the items held back from the page before (one run of
/// close names, <see cref="DriveNames.RunKey"/>), written by <see cref="DriveCursorText"/>.
/// </summary>
internal sealed record DriveListCursor(string Token, List<DriveFile> Held)
{
    public string Write() => DriveCursorText.Write(this);

    public static DriveListCursor? Read(string? cursor) =>
        cursor is null ? null : DriveCursorText.Read<DriveListCursor>(cursor, "Not a cursor of this folder.");
}
