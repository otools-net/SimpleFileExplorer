using System.Globalization;
using System.Net;
using Otools.Net.Sfe.Core.Connections.WebDav;

namespace Otools.Net.Sfe.Core.Connections.Nextcloud;

/// <summary>
/// The previews a Nextcloud makes of pictures, videos and documents (agents/docs/features/nextcloud.md#previews):
/// <c>index.php/core/preview?fileId=…</c> at the server's address, signed in as for WebDAV. Asked only for a file
/// the server says has one (<c>nc:has-preview</c>); a file without one, or a preview refused, has none: null.
/// </summary>
internal sealed class NextcloudPreviews(WebDavApi api, Uri server)
{
    /// <summary>The largest preview read; past it, none.</summary>
    public const int MaxBytes = 4 * 1024 * 1024;

    public async Task<RemoteContent?> GetAsync(WebDavEntry entry, int size, CancellationToken cancellationToken)
    {
        if (entry.IsFolder || entry.Id is not { } id || entry.HasPreview == false)
            return null;
        var pixels = Math.Clamp(size, 16, 2048).ToString(CultureInfo.InvariantCulture);
        // a=1: the picture's own proportions, its longest side the size asked.
        var address = new Uri(
            server,
            $"index.php/core/preview?fileId={Uri.EscapeDataString(id)}&x={pixels}&y={pixels}&a=1"
        );
        using var response = await api.SendAsync(HttpMethod.Get, address, _ => { }, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Unauthorized || (int)response.StatusCode >= 500)
            throw WebDavErrors.FromAnswer(response);
        if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentLength > MaxBytes)
            return null;
        var type = response.Content.Headers.ContentType?.MediaType;
        if (type is null || !type.StartsWith("image/", StringComparison.Ordinal))
            return null;
        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        if (bytes.Length is 0 or > MaxBytes)
            return null;
        return new RemoteContent(new MemoryStream(bytes), bytes.Length, bytes.Length, ContentType: type);
    }
}
