namespace Otools.Net.Sfe.Core.Options.FileHandling;

/// <remarks>
/// The lists start empty and get their defaults from <see cref="ApplyDefaults"/> when not configured: the
/// configuration binder adds configured items to a list's initial items instead of replacing them.
/// </remarks>
public sealed class FileTypeOptions
{
    /// <summary>
    /// The extensions of images when the configuration names none: with HEIC and camera RAW files, which SFE shows
    /// through pictures of its own (<see cref="Pictures.PictureFormats"/>).
    /// </summary>
    public static readonly string[] DefaultImages =
    [
        "bmp",
        "gif",
        "jpeg",
        "jpg",
        "png",
        "tif",
        "tiff",
        "webp",
        "avif",
        .. Pictures.PictureFormats.Extensions,
    ];

    /// <summary>The extensions of videos when the configuration names none.</summary>
    public static readonly string[] DefaultVideos =
    [
        "3gp",
        "avi",
        "flv",
        "m4v",
        "mkv",
        "mov",
        "mp4",
        "mpeg",
        "mpg",
        "ts",
        "webm",
        "wmv",
    ];

    /// <summary>The extensions of audio files when the configuration names none.</summary>
    public static readonly string[] DefaultAudio = ["aac", "flac", "m4a", "mp3", "ogg", "opus", "wav"];

    /// <summary>The extensions (without the dot) of the files shown as images.</summary>
    public List<string> Images { get; set; } = [];

    /// <summary>The extensions (without the dot) of the files played as videos.</summary>
    public List<string> Videos { get; set; } = [];

    /// <summary>The extensions (without the dot) of the files played as audio.</summary>
    public List<string> Audio { get; set; } = [];

    /// <summary>
    /// More extensions the web client shows as text, besides the ones it knows (<c>.txt</c>, <c>.log</c>, <c>.json</c>,
    /// code...): not media, so not in the other lists. Without a dot, lower case.
    /// </summary>
    public List<string> Text { get; set; } = [];

    /// <param name="isConfigured">Whether the configuration has a value for the named list.</param>
    public void ApplyDefaults(Func<string, bool> isConfigured)
    {
        if (!isConfigured(nameof(Images)))
            Images = [.. DefaultImages];
        if (!isConfigured(nameof(Videos)))
            Videos = [.. DefaultVideos];
        if (!isConfigured(nameof(Audio)))
            Audio = [.. DefaultAudio];
    }
}
