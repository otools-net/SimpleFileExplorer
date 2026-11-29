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

    /// <summary>Items per page of a folder: Drive's largest.</summary>
    public const int PageSize = 1000;

    /// <summary>What SFE reads of a file.</summary>
    public const string FileFields =
        "id,name,mimeType,size,modifiedTime,createdTime,md5Checksum,parents,trashed,driveId,"
        + "capabilities(canEdit,canAddChildren)";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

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

    private async Task<T> GetAsync<T>(string address, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(
            () => new HttpRequestMessage(HttpMethod.Get, Base + address),
            cancellationToken
        );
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

    /// <summary>
    /// Sends a request made by <paramref name="make"/> (made again for the second try) with the access token; a
    /// success is answered with its body unread, anything else thrown.
    /// </summary>
    private async Task<HttpResponseMessage> SendAsync(
        Func<HttpRequestMessage> make,
        CancellationToken cancellationToken
    )
    {
        var response = await SendOnceAsync(make, fresh: false, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            response.Dispose();
            response = await SendOnceAsync(make, fresh: true, cancellationToken);
        }
        if (response.IsSuccessStatusCode)
            return response;

        using (response)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            throw GoogleDriveErrors.FromAnswer(response, body);
        }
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
