using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using Otools.Net.Sfe.Core.Connections.Uploading;

namespace Otools.Net.Sfe.Core.Connections.WebDav;

/// <summary>
/// Uploads to a WebDAV server, which takes a file in one <c>PUT</c>: the parts wait in a file of the SFE server
/// (<see cref="SpooledUploads"/>, the session is its id) until the finish, which makes the folders missing on the way,
/// places the name (<see cref="WebDavWrites.PlaceAsync"/>) and sends the file. The date on the uploader's computer is
/// sent as <c>X-OC-MTime</c> (Nextcloud and ownCloud keep it; other servers ignore it).
/// </summary>
internal sealed class WebDavUploads(WebDavApi api, SpooledUploads spools, WebDavWrites writes)
{
    public string Begin(long length) => spools.Begin(length);

    public Task AppendAsync(string upload, long offset, Stream part, CancellationToken cancellationToken) =>
        spools.AppendAsync(upload, offset, part, cancellationToken);

    /// <summary>Sends the file to <paramref name="full"/> (from the address) and forgets the parts.</summary>
    public async Task<WebDavEntry> FinishAsync(
        string upload,
        string full,
        RemoteUploadTarget target,
        CancellationToken cancellationToken
    )
    {
        await using (var held = spools.OpenRead(upload, target.Length))
        {
            await writes.EnsureFolderAsync(RemotePaths.Parent(full), cancellationToken);
            var (path, overwrite) = await writes.PlaceAsync(full, target.Conflict, false, cancellationToken);
            await PutAsync(path, held, overwrite, target.Modified, cancellationToken);
            full = path;
        }
        spools.Remove(upload);
        return new WebDavEntry(full, false, target.Length, target.Modified?.UtcDateTime ?? DateTime.UtcNow);
    }

    private async Task PutAsync(
        string path,
        Stream content,
        bool overwrite,
        DateTimeOffset? modified,
        CancellationToken cancellationToken
    )
    {
        using var response = await api.SendAsync(
            HttpMethod.Put,
            api.AddressOf(path),
            request =>
            {
                // Disposed with the request; the caller disposes it too, after a failure.
                request.Content = new StreamContent(content);
                request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
                request.Content.Headers.ContentLength = content.Length;
                if (!overwrite)
                    request.Headers.IfNoneMatch.Add(EntityTagHeaderValue.Any);
                if (modified is { } date)
                    request.Headers.Add("X-OC-MTime", date.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture));
            },
            cancellationToken
        );
        if (response.StatusCode == HttpStatusCode.PreconditionFailed)
            throw new RemoteStorageException(RemoteErrorKind.Exists, $"“{RemotePaths.NameOf(path)}” is already there.");
        if (!response.IsSuccessStatusCode)
            throw WebDavErrors.FromAnswer(response);
    }
}
