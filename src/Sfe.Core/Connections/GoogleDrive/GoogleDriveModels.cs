using System.Text.Json.Serialization;

namespace Otools.Net.Sfe.Core.Connections.GoogleDrive;

// What Drive's REST API v3 and Google's token endpoint answer, as far as SFE reads them (names as in the JSON,
// read by GoogleDriveApi.Json: camel case, numbers given as text).

/// <summary>A file or folder (<c>files</c> resource); <see cref="Size"/> is null for folders and Google Docs.</summary>
internal sealed record DriveFile(
    string Id,
    string Name,
    string MimeType,
    long? Size = null,
    DateTime? ModifiedTime = null,
    DateTime? CreatedTime = null,
    string? Md5Checksum = null,
    List<string>? Parents = null,
    bool Trashed = false,
    DriveFileCapabilities? Capabilities = null,
    string? DriveId = null
)
{
    public const string FolderType = "application/vnd.google-apps.folder";

    /// <summary>
    /// Google's own documents (Docs, Sheets, Slides, Forms, shortcuts…) have no content to download.
    /// </summary>
    public const string GoogleTypePrefix = "application/vnd.google-apps.";

    public bool IsFolder => MimeType == FolderType;

    public bool Downloadable => !MimeType.StartsWith(GoogleTypePrefix, StringComparison.Ordinal);
}

/// <summary>
/// What SFE writes of an item (the body of a create, change or copy); what is null is left out of the JSON.
/// </summary>
internal sealed record DriveMetadata(
    string? Name = null,
    string? MimeType = null,
    List<string>? Parents = null,
    bool? Trashed = null,
    DateTime? ModifiedTime = null
);

internal sealed record DriveFileCapabilities(bool CanEdit = true, bool CanAddChildren = true);

internal sealed record DriveFileList(List<DriveFile>? Files, string? NextPageToken);

/// <summary>A shared drive (<c>drives</c> resource); its id is also the id of its top folder.</summary>
internal sealed record DriveSharedDrive(string Id, string Name, DriveFileCapabilities? Capabilities = null);

internal sealed record DriveSharedDriveList(List<DriveSharedDrive>? Drives, string? NextPageToken);

/// <summary>The account (<c>about</c>): who it is and its storage.</summary>
internal sealed record DriveAbout(DriveUser? User, DriveQuota? StorageQuota);

/// <param name="EmailAddress">The account's address.</param>
/// <param name="PermissionId">The account's id in Drive, the same in every file it is given.</param>
/// <param name="DisplayName">Its name.</param>
internal sealed record DriveUser(string? EmailAddress, string? PermissionId, string? DisplayName);

/// <param name="Limit">Absent for an account without a limit.</param>
/// <param name="Usage">Bytes used.</param>
internal sealed record DriveQuota(long? Limit, long? Usage);

/// <summary>
/// An error of the API: <c>{"error":{"code":404,"message":…,"errors":[{"reason":"notFound"}]}}</c>.
/// </summary>
internal sealed record DriveErrorAnswer(DriveError? Error);

internal sealed record DriveError(int Code, string? Message, List<DriveErrorReason>? Errors);

internal sealed record DriveErrorReason(string? Reason);

/// <summary>
/// What the token endpoint answers, a token or an error (<c>invalid_grant</c>, <c>invalid_client</c>).
/// </summary>
internal sealed record GoogleTokenAnswer(
    [property: JsonPropertyName("access_token")] string? AccessToken,
    [property: JsonPropertyName("expires_in")] int? ExpiresIn,
    [property: JsonPropertyName("refresh_token")] string? RefreshToken,
    [property: JsonPropertyName("error")] string? Error
);

/// <summary>The app registered at Google Cloud's console: its client ID and secret (a web application's).</summary>
internal sealed record GoogleClient(string Id, string Secret);

/// <summary>An item to name in a folder (<see cref="DriveWrites.PlaceAsync"/>).</summary>
/// <param name="Name">The name wanted.</param>
/// <param name="IsFolder">The item is a folder.</param>
/// <param name="Conflict">The choice when the name is taken.</param>
/// <param name="Self">The item's id when it is already in Drive (moved, uploaded): its own name is no clash.</param>
internal sealed record DrivePlacing(string Name, bool IsFolder, RemoteConflict Conflict, string? Self = null);

/// <summary>A folder as the API's queries name it: its id, and the shared drive it is in (null in My Drive).</summary>
internal sealed record DriveFolder(string Id, string? DriveId);

/// <summary>An item of an account's tree as SFE shows it (<see cref="DrivePaths"/>).</summary>
/// <param name="Name">As shown (<see cref="DriveNames"/>).</param>
/// <param name="Folder">For a folder of Drive (My Drive, a shared drive, a folder): what lists it.</param>
/// <param name="File">Drive's item; null for My Drive, a shared drive and the folders above them.</param>
/// <param name="ReadOnly">The account can't change it.</param>
internal sealed record DriveEntry(string Name, DriveFolder? Folder, DriveFile? File, bool ReadOnly)
{
    public bool IsFolder => File?.IsFolder ?? true;
}
