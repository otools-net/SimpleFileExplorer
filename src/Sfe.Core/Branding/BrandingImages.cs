using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Files.DiskAccess;
using Otools.Net.Sfe.Core.Settings;

namespace Otools.Net.Sfe.Core.Branding;

/// <summary>
/// The logo and the sign-in page's picture (agents/docs/features/branding.md), kept in a <c>branding</c> folder beside
/// the server's settings file, as <c>logo.png</c>, <c>background.jpg</c>…: one file per kind, saved only once checked
/// (<see cref="BrandingImageCheck"/>). A backup takes them with the settings.
/// </summary>
public sealed class BrandingImages(SettingsStore settings, ILogger<BrandingImages> logger)
{
    /// <summary>The folder of the pictures.</summary>
    public string Folder { get; } = Path.Combine(Path.GetDirectoryName(settings.FilePath) ?? string.Empty, "branding");

    /// <summary>The picture of <paramref name="kind"/>; null when none was given (or it can't be read).</summary>
    public BrandingImage? Find(BrandingImageKind kind)
    {
        foreach (var format in BrandingImageFormat.All)
        {
            var file = new FileInfo(PathOf(kind, format));
            if (file.Exists)
                return new BrandingImage(file.FullName, format, file.LastWriteTimeUtc, file.Length);
        }

        return null;
    }

    /// <summary>
    /// Saves <paramref name="content"/> as the picture of <paramref name="kind"/>, in place of the one before;
    /// why it is refused otherwise (nothing changes then).
    /// </summary>
    /// <exception cref="IOException">The folder can't be written.</exception>
    public async Task<string?> SaveAsync(
        BrandingImageKind kind,
        byte[] content,
        CancellationToken cancellationToken = default
    )
    {
        var (format, problem) = BrandingImageCheck.Check(kind, content);
        if (format is null)
            return problem;

        Directory.CreateDirectory(Folder);
        var target = PathOf(kind, format);
        var temporary = target + ".tmp";
        await File.WriteAllBytesAsync(temporary, content, cancellationToken);
        await FileReplacing.MoveAsync(temporary, target, cancellationToken);
        foreach (var other in BrandingImageFormat.All.Where(f => f != format))
            File.Delete(PathOf(kind, other));
        logger.LogInformation("The {Kind} picture of the branding was replaced ({Bytes} bytes)", kind, content.Length);
        return null;
    }

    /// <summary>Removes the picture of <paramref name="kind"/>: SFE's own shows again.</summary>
    /// <exception cref="IOException">The file can't be deleted.</exception>
    public void Remove(BrandingImageKind kind)
    {
        foreach (var format in BrandingImageFormat.All)
            File.Delete(PathOf(kind, format));
        logger.LogInformation("The {Kind} picture of the branding was removed", kind);
    }

    private string PathOf(BrandingImageKind kind, BrandingImageFormat format) =>
        Path.Combine(Folder, $"{kind.ToString().ToLowerInvariant()}.{format.Extension}");
}
