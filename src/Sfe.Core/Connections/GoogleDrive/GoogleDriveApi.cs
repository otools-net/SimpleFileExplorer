using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Otools.Net.Sfe.Core.Connections.GoogleDrive;

/// <summary>
/// The calls SFE makes to Drive's REST API v3, with the account's access token: plain JSON over the client of
/// <see cref="OutboundPolicy"/> (no SDK: agents/docs/features/google-drive.md). An access token refused once is
/// fetched again before the call is tried a second time; refused again, the sign-in has ended. Shared drives are
/// always included (<c>supportsAllDrives</c>).
/// </summary>
internal sealed class GoogleDriveApi(HttpClient http, Func<bool, CancellationToken, Task<string>> accessToken)
{
    public const string Base = "https://www.googleapis.com/drive/v3/";

    /// <summary>Where uploads start (resumable sessions: <see cref="DriveUploads"/>).</summary>
    public const string UploadBase = "https://www.googleapis.com/upload/drive/v3/";

    /// <summary>Items per page of a folder: Drive's largest.</summary>
    public const int PageSize = 1000;

    /// <summary>What SFE reads of a file.</summary>
    public const string FileFields =
        "id,name,mimeType,size,modifiedTime,createdTime,md5Checksum,parents,trashed,driveId,"
        + "capabilities(canEdit,canAddChildren)";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>What a call changing an item adds to its address: shared drives, and the fields answered.</summary>
    public static readonly string WriteQuery = $"supportsAllDrives=true&fields={Uri.EscapeDataString(FileFields)}";

    /// <summary>
    /// A page of the items of <paramref name="folder"/> (not in the trash), by name; only those named
    /// <paramref name="name"/> when given (Drive compares names its own way: callers compare again).
    /// </summary>
    public Task<DriveFileList> ChildrenAsync(
        DriveFolder folder,
        string? name,
        string? pageToken,
        CancellationToken cancellationToken
    )
    {
        var query = $"'{Quoted(folder.Id)}' in parents and trashed = false";
        if (name is not null)
            query += $" and name = '{Quoted(name)}'";
        var address =
            $"files?q={Uri.EscapeDataString(query)}&pageSize={PageSize}&orderBy=name"
            + $"&fields={Uri.EscapeDataString($"nextPageToken,files({FileFields})")}"
            + Corpora(folder)
            + (pageToken is null ? "" : $"&pageToken={Uri.EscapeDataString(pageToken)}");
        return GetAsync<DriveFileList>(address, cancellationToken);
    }

    /// <summary>A file by its id; null when Drive doesn't know it (or not for this account).</summary>
    public async Task<DriveFile?> FileAsync(string id, CancellationToken cancellationToken)
    {
        try
        {
            return await GetAsync<DriveFile>(
                $"files/{Uri.EscapeDataString(id)}?supportsAllDrives=true&fields={Uri.EscapeDataString(FileFields)}",
                cancellationToken
            );
        }
        catch (RemoteStorageException error) when (error.Kind == RemoteErrorKind.NotFound)
        {
            return null;
        }
    }

    /// <summary>Every shared drive the account sees, page after page.</summary>
    public async Task<IReadOnlyList<DriveSharedDrive>> SharedDrivesAsync(CancellationToken cancellationToken)
    {
        var drives = new List<DriveSharedDrive>();
        string? pageToken = null;
        do
        {
            var page = await GetAsync<DriveSharedDriveList>(
                "drives?pageSize=100&fields=nextPageToken,drives(id,name,capabilities(canAddChildren))"
                    + (pageToken is null ? "" : $"&pageToken={Uri.EscapeDataString(pageToken)}"),
                cancellationToken
            );
            drives.AddRange(page.Drives ?? []);
            pageToken = page.NextPageToken;
        } while (pageToken is not null);
        return drives;
    }

    /// <summary>The account: <paramref name="fields"/> of <c>about</c> (Drive asks which).</summary>
    public Task<DriveAbout> AboutAsync(string fields, CancellationToken cancellationToken) =>
        GetAsync<DriveAbout>($"about?fields={Uri.EscapeDataString(fields)}", cancellationToken);

    /// <summary>A file's content, or the part asked for: the answer, its body not read yet.</summary>
    public Task<HttpResponseMessage> DownloadAsync(
        string id,
        RemoteRange? range,
        CancellationToken cancellationToken
    ) =>
        SendAsync(
            () =>
            {
                var request = new HttpRequestMessage(
                    HttpMethod.Get,
                    $"{Base}files/{Uri.EscapeDataString(id)}?alt=media&supportsAllDrives=true"
                );
                if (range is not null)
                    request.Headers.Range = new RangeHeaderValue(range.From, range.To);
                return request;
            },
            cancellationToken
        );

    /// <summary>A new item (a folder: <see cref="DriveFile.FolderType"/>) in the parent its metadata names.</summary>
    public Task<DriveFile> CreateAsync(DriveMetadata metadata, CancellationToken cancellationToken) =>
        WriteAsync<DriveFile>(HttpMethod.Post, $"files?{WriteQuery}", metadata, cancellationToken);

    /// <summary>
    /// Changes an item: its name, date, trashed state, and its folder (<paramref name="parents"/>: the one it goes
    /// into and those it leaves, as Drive gives an item one parent).
    /// </summary>
    public Task<DriveFile> UpdateAsync(
        string id,
        DriveMetadata metadata,
        (string Add, IReadOnlyList<string> Remove)? parents,
        CancellationToken cancellationToken
    )
    {
        var address = $"files/{Uri.EscapeDataString(id)}?{WriteQuery}";
        if (parents is var (add, remove))
        {
            address +=
                $"&addParents={Uri.EscapeDataString(add)}"
                + $"&removeParents={Uri.EscapeDataString(string.Join(',', remove))}";
        }
        return WriteAsync<DriveFile>(HttpMethod.Patch, address, metadata, cancellationToken);
    }

    /// <summary>A copy of a file (never of a folder: Drive has no folder copy) as its metadata says.</summary>
    public Task<DriveFile> CopyAsync(string id, DriveMetadata metadata, CancellationToken cancellationToken) =>
        WriteAsync<DriveFile>(
            HttpMethod.Post,
            $"files/{Uri.EscapeDataString(id)}/copy?{WriteQuery}",
            metadata,
            cancellationToken
        );

    /// <summary>
    /// Sends a request made by <paramref name="make"/> (made again for the second try) with the access token; a
    /// success is answered with its body unread, anything else thrown.
    /// </summary>
    public async Task<HttpResponseMessage> SendAsync(Func<HttpRequestMessage> make, CancellationToken cancellationToken)
    {
        var response = await SendAnyAsync(make, cancellationToken);
        if (response.IsSuccessStatusCode)
            return response;
        throw await FailureOfAsync(response, cancellationToken);
    }

    /// <summary>
    /// As <see cref="SendAsync"/>, but any answer is given back but a refused access token (an upload's part is
    /// answered 308 until the last).
    /// </summary>
    public async Task<HttpResponseMessage> SendAnyAsync(
        Func<HttpRequestMessage> make,
        CancellationToken cancellationToken
    )
    {
        var response = await SendOnceAsync(make, fresh: false, cancellationToken);
        if (response.StatusCode != HttpStatusCode.Unauthorized)
            return response;
        response.Dispose();
        response = await SendOnceAsync(make, fresh: true, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            throw await FailureOfAsync(response, cancellationToken);
        return response;
    }

    /// <summary>The error of an answer that is not a success (the answer disposed).</summary>
    public static async Task<RemoteStorageException> FailureOfAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken
    )
    {
        using (response)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            return GoogleDriveErrors.FromAnswer(response, body);
        }
    }

    /// <summary>The JSON of an answer as <typeparamref name="T"/>; an answer of another shape is unavailable.</summary>
    public static async Task<T> ReadAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<T>(Json, cancellationToken)
                ?? throw new JsonException("No answer.");
        }
        catch (Exception error) when (GoogleDriveErrors.Map(error) is { } mapped)
        {
            throw mapped;
        }
    }

    private async Task<T> WriteAsync<T>(
        HttpMethod method,
        string address,
        DriveMetadata body,
        CancellationToken cancellationToken
    )
    {
        using var response = await SendAsync(
            () => new HttpRequestMessage(method, Base + address) { Content = JsonContent.Create(body, options: Json) },
            cancellationToken
        );
        return await ReadAsync<T>(response, cancellationToken);
    }

    private async Task<T> GetAsync<T>(string address, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(
            () => new HttpRequestMessage(HttpMethod.Get, Base + address),
            cancellationToken
        );
        return await ReadAsync<T>(response, cancellationToken);
    }

    private async Task<HttpResponseMessage> SendOnceAsync(
        Func<HttpRequestMessage> make,
        bool fresh,
        CancellationToken cancellationToken
    )
    {
        var token = await accessToken(fresh, cancellationToken);
        using var request = make();
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        try
        {
            return await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (Exception error) when (GoogleDriveErrors.Map(error) is { } mapped)
        {
            throw mapped;
        }
    }

    /// <summary>Inside a shared drive, the query must name it; elsewhere the account's own files.</summary>
    private static string Corpora(DriveFolder folder) =>
        folder.DriveId is { } drive
            ? $"&corpora=drive&driveId={Uri.EscapeDataString(drive)}"
                + "&supportsAllDrives=true&includeItemsFromAllDrives=true"
            : "&supportsAllDrives=true&includeItemsFromAllDrives=true";

    /// <summary>A text inside a query's quotes: <c>\</c> and <c>'</c> escaped.</summary>
    private static string Quoted(string text) => text.Replace("\\", "\\\\").Replace("'", "\\'");
}
