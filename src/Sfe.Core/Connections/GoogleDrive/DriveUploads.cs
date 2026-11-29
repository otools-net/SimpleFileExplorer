using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Connections.GoogleDrive;

/// <summary>
/// Uploads as Drive's resumable sessions: started in the file's folder under a partial name (<c>name.1a2b3c4d
/// .sfe-partial</c>) with the file's length, parts sent in order (each but the last a multiple of
/// <see cref="PartMultiple"/>); Drive makes the file with the last byte, and the finish gives it its name (by the
/// choice for a name taken: <see cref="DriveWrites.PlaceAsync"/>), its folder and its date. The session SFE keeps
/// is <c>length address</c>: Drive's address of the session, which needs no other key.
/// </summary>
internal sealed class DriveUploads(GoogleDriveApi api, DrivePaths paths, DriveWrites writes)
{
    /// <summary>Drive takes the parts before the last in multiples of 256 KiB.</summary>
    public const int PartMultiple = 256 * 1024;

    /// <summary>Drive's answer to a part that isn't the last: "resume incomplete", with what it has.</summary>
    private const HttpStatusCode ResumeIncomplete = (HttpStatusCode)308;

    public async Task<string> BeginAsync(string path, long length, CancellationToken cancellationToken)
    {
        var folder = await writes.EnsureFolderAsync(RemotePaths.Parent(path), cancellationToken);
        var parentId = await paths.RealIdAsync(folder, cancellationToken) ?? folder.Id;
        var partial = $"{RemotePaths.NameOf(path)}.{Guid.NewGuid().ToString("N")[..8]}{LibraryPaths.PartialSuffix}";
        var metadata = new DriveMetadata(Name: partial, Parents: [parentId]);
        using var response = await api.SendAsync(
            () =>
            {
                var request = new HttpRequestMessage(
                    HttpMethod.Post,
                    $"{GoogleDriveApi.UploadBase}files?uploadType=resumable&{GoogleDriveApi.WriteQuery}"
                )
                {
                    Content = JsonContent.Create(metadata, options: GoogleDriveApi.Json),
                };
                request.Headers.Add("X-Upload-Content-Length", length.ToString(CultureInfo.InvariantCulture));
                return request;
            },
            cancellationToken
        );
        var address = response.Headers.Location;
        if (address is null || !address.IsAbsoluteUri || !IsSessionAddress(address))
            throw new RemoteStorageException(RemoteErrorKind.Unavailable, "Google Drive started no upload.");
        return $"{length.ToString(CultureInfo.InvariantCulture)} {address.AbsoluteUri}";
    }

    /// <summary>
    /// Sends the part at <paramref name="offset"/>; Drive having another length than it should after it is
    /// <see cref="RemoteErrorKind.WrongOffset"/> with what Drive has (from the <c>Range</c> of its 308).
    /// </summary>
    public async Task AppendAsync(string upload, long offset, Stream part, CancellationToken cancellationToken)
    {
        var (length, address) = Read(upload);
        var bytes = await BytesAsync(part, cancellationToken);
        var end = offset + bytes.Length;
        if (bytes.Length == 0)
            return;
        if (end > length)
            throw new RemoteStorageException(RemoteErrorKind.Refused, "The part goes past the end of the file.");
        if (end < length && bytes.Length % PartMultiple != 0)
        {
            throw new RemoteStorageException(
                RemoteErrorKind.Refused,
                "Google Drive takes the parts of an upload in multiples of 256 KiB, but for the last."
            );
        }

        using var response = await api.SendAnyAsync(
            () => Put(address, new ByteArrayContent(bytes), $"bytes {offset}-{end - 1}/{length}"),
            cancellationToken
        );
        var received = await ReceivedAsync(response, length, cancellationToken);
        if (received != end)
        {
            throw new RemoteStorageException(
                RemoteErrorKind.WrongOffset,
                "Google Drive has another part of this upload."
            )
            {
                Offset = received,
            };
        }
    }

    /// <summary>
    /// The file Drive made with the last part (an empty file made now), given its name and folder by
    /// <paramref name="target"/> (a path from the top of the tree), and its date.
    /// </summary>
    public async Task<DriveFile> FinishAsync(
        string upload,
        RemoteUploadTarget target,
        CancellationToken cancellationToken
    )
    {
        var (length, address) = Read(upload);
        using var response = await api.SendAnyAsync(
            () => Put(address, new ByteArrayContent([]), $"bytes */{length}"),
            cancellationToken
        );
        if (response.StatusCode == ResumeIncomplete)
        {
            var received = await ReceivedAsync(response, length, cancellationToken);
            throw new RemoteStorageException(RemoteErrorKind.Refused, $"The upload holds {received} bytes.");
        }
        if (!response.IsSuccessStatusCode)
            throw await GoogleDriveApi.FailureOfAsync(response, cancellationToken);
        var file = await GoogleDriveApi.ReadAsync<DriveFile>(response, cancellationToken);

        var parent = await writes.ParentAsync(target.Path, cancellationToken);
        var name = RemotePaths.NameOf(target.Path);
        name = await writes.PlaceAsync(parent, new(name, false, target.Conflict, file.Id), cancellationToken);
        var metadata = new DriveMetadata(Name: name, ModifiedTime: target.Modified?.UtcDateTime);
        return await writes.PutAsync(file, parent, metadata, cancellationToken);
    }

    /// <summary>
    /// How many bytes Drive has: all on a success (the file made), else the end of the <c>Range</c> of a 308
    /// (none without one); any other answer thrown.
    /// </summary>
    private static async Task<long> ReceivedAsync(
        HttpResponseMessage response,
        long length,
        CancellationToken cancellationToken
    )
    {
        if (response.IsSuccessStatusCode)
            return length;
        if (response.StatusCode != ResumeIncomplete)
            throw await GoogleDriveApi.FailureOfAsync(response, cancellationToken);
        if (!response.Headers.TryGetValues("Range", out var values))
            return 0;
        // "bytes=0-1048575"
        var range = values.First();
        var dash = range.LastIndexOf('-');
        return dash > 0 && long.TryParse(range[(dash + 1)..], CultureInfo.InvariantCulture, out var last)
            ? last + 1
            : 0;
    }

    private static HttpRequestMessage Put(Uri address, HttpContent content, string range)
    {
        content.Headers.TryAddWithoutValidation("Content-Range", range);
        return new HttpRequestMessage(HttpMethod.Put, address) { Content = content };
    }

    private static async Task<byte[]> BytesAsync(Stream part, CancellationToken cancellationToken)
    {
        using var bytes = new MemoryStream();
        await part.CopyToAsync(bytes, cancellationToken);
        return bytes.ToArray();
    }

    /// <summary>A session's length and address; anything else is no upload of this storage.</summary>
    private static (long Length, Uri Address) Read(string upload)
    {
        var space = upload.IndexOf(' ');
        if (
            space > 0
            && long.TryParse(upload[..space], CultureInfo.InvariantCulture, out var length)
            && Uri.TryCreate(upload[(space + 1)..], UriKind.Absolute, out var address)
            && IsSessionAddress(address)
        )
        {
            return (length, address);
        }
        throw new RemoteStorageException(RemoteErrorKind.NotFound, "No such upload in Google Drive.");
    }

    /// <summary>Drive's own upload address: SFE never sends a file's bytes anywhere else.</summary>
    private static bool IsSessionAddress(Uri address) =>
        address.Scheme == Uri.UriSchemeHttps
        && address.AbsoluteUri.StartsWith(GoogleDriveApi.UploadBase, StringComparison.Ordinal);
}
