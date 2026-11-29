using System.Net;
using System.Text.RegularExpressions;

namespace Otools.Net.Sfe.Core.Connections.GoogleDrive;

/// <summary>
/// Google Drive's thumbnails (agents/docs/features/google-drive.md#thumbnails): a file's <c>thumbnailLink</c> is
/// short-lived (hours) and at Google's picture hosts (<c>*.googleusercontent.com</c>), so it is asked for each time
/// and fetched by the server with the access token, sized by its <c>=s&lt;pixels&gt;</c> end. Drive also tells the
/// picture's or video's size and a video's length, given with it. A file without one (Drive makes them for pictures,
/// videos, PDFs and its own documents), or a link refused, has none: null, never an error.
/// </summary>
internal sealed partial class DriveThumbnails(GoogleDriveApi api)
{
    /// <summary>The largest thumbnail read; past it, none.</summary>
    public const int MaxBytes = 4 * 1024 * 1024;

    public async Task<RemoteThumbnail?> GetAsync(DriveFile file, int size, CancellationToken cancellationToken)
    {
        if (file.IsFolder)
            return null;
        var info = await api.ThumbnailFileAsync(file.Id, cancellationToken);
        if (!info.HasThumbnail || Sized(info.ThumbnailLink, size) is not { } address)
            return null;

        using var response = await api.SendAnyAsync(
            () => new HttpRequestMessage(HttpMethod.Get, address),
            cancellationToken
        );
        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden)
            return null;
        if (!response.IsSuccessStatusCode)
            throw await GoogleDriveApi.FailureOfAsync(response, cancellationToken);
        if (response.Content.Headers.ContentLength > MaxBytes)
            return null;
        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        if (bytes.Length is 0 or > MaxBytes)
            return null;
        var type = response.Content.Headers.ContentType?.MediaType ?? "image/jpeg";
        return new RemoteThumbnail(bytes, type, MediaOf(info));
    }

    /// <summary>The link asking for a picture <paramref name="size"/> pixels on its longest side.</summary>
    internal static Uri? Sized(string? link, int size)
    {
        if (!Uri.TryCreate(link, UriKind.Absolute, out var address) || address.Scheme != Uri.UriSchemeHttps)
            return null;
        var sized = SizeEnd().Replace(address.AbsoluteUri, $"=s{Math.Clamp(size, 16, 2048)}");
        return new Uri(sized);
    }

    /// <summary>
    /// The size of the picture as seen (turned a quarter: width and height swapped), or a video's size and length.
    /// </summary>
    internal static RemoteMedia? MediaOf(DriveThumbnailFile file)
    {
        RemoteMedia media = file switch
        {
            { VideoMediaMetadata: { } video } => new(
                video.Width,
                video.Height,
                video.DurationMillis is { } milliseconds ? milliseconds / 1000.0 : null
            ),
            { ImageMediaMetadata: { Rotation: 1 or 3 } turned } => new(turned.Height, turned.Width, null),
            { ImageMediaMetadata: { } image } => new(image.Width, image.Height, null),
            _ => new(null, null, null),
        };
        return media.IsKnown ? media : null;
    }

    [GeneratedRegex(@"=s\d+$")]
    private static partial Regex SizeEnd();
}
