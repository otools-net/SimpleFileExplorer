namespace Otools.Net.Sfe.Core.Connections.GoogleDrive;

/// <summary>
/// The cursor of a connection's changes (<see cref="DriveChanges"/>): Drive's page token of each corpus the
/// connection's root folder covers, My Drive (<see cref="Mine"/>) and the shared drives by id, with the names they
/// were shown by. <see cref="AllDrives"/>: every shared drive the account sees is followed (the root is the top or
/// Shared drives), so one added, gone or renamed means listing again. Written by <see cref="DriveCursorText"/>.
/// </summary>
internal sealed record DriveChangeCursor(string? Mine, Dictionary<string, DriveCorpusToken> Drives, bool AllDrives)
{
    public string Write() => DriveCursorText.Write(this);

    public static DriveChangeCursor Read(string cursor) =>
        DriveCursorText.Read<DriveChangeCursor>(cursor, "Not a change cursor of Google Drive.");
}
