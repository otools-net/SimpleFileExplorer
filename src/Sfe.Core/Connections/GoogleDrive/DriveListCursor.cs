using System.Text;
using System.Text.Json;

namespace Otools.Net.Sfe.Core.Connections.GoogleDrive;

/// <summary>
/// The cursor of a folder's pages: Drive's page token, and the items held back from the page before (one run of
/// close names, <see cref="DriveNames.RunKey"/>). Base64url JSON: opaque to the routes, never shown.
/// </summary>
internal sealed record DriveListCursor(string Token, List<DriveFile> Held)
{
    public string Write() =>
        Convert
            .ToBase64String(JsonSerializer.SerializeToUtf8Bytes(this, GoogleDriveApi.Json))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    public static DriveListCursor? Read(string? cursor)
    {
        if (cursor is null)
            return null;
        try
        {
            var base64 = cursor.Replace('-', '+').Replace('_', '/');
            var bytes = Convert.FromBase64String(base64.PadRight(base64.Length + (4 - base64.Length % 4) % 4, '='));
            return JsonSerializer.Deserialize<DriveListCursor>(Encoding.UTF8.GetString(bytes), GoogleDriveApi.Json);
        }
        catch (Exception error) when (error is FormatException or JsonException)
        {
            throw new RemoteStorageException(RemoteErrorKind.Refused, "Not a cursor of this folder.", inner: error);
        }
    }
}
