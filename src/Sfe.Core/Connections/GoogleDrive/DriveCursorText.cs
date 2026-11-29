using System.Text;
using System.Text.Json;

namespace Otools.Net.Sfe.Core.Connections.GoogleDrive;

/// <summary>
/// The text of SFE's own cursors over Drive (a folder's pages, the changes): base64url JSON, opaque to the routes,
/// never shown. A text that isn't one is <see cref="RemoteErrorKind.Refused"/>.
/// </summary>
internal static class DriveCursorText
{
    public static string Write<T>(T cursor) =>
        Convert
            .ToBase64String(JsonSerializer.SerializeToUtf8Bytes(cursor, GoogleDriveApi.Json))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    public static T Read<T>(string cursor, string refusal)
    {
        try
        {
            var base64 = cursor.Replace('-', '+').Replace('_', '/');
            var bytes = Convert.FromBase64String(base64.PadRight(base64.Length + (4 - base64.Length % 4) % 4, '='));
            return JsonSerializer.Deserialize<T>(Encoding.UTF8.GetString(bytes), GoogleDriveApi.Json)
                ?? throw new JsonException("No cursor.");
        }
        catch (Exception error) when (error is FormatException or JsonException)
        {
            throw new RemoteStorageException(RemoteErrorKind.Refused, refusal, inner: error);
        }
    }
}
