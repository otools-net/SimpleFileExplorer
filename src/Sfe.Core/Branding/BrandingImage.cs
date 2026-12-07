namespace Otools.Net.Sfe.Core.Branding;

/// <param name="Path">The file's full path.</param>
/// <param name="Format">Its format.</param>
/// <param name="Modified">When it was saved.</param>
/// <param name="Length">Its size in bytes.</param>
public sealed record BrandingImage(string Path, BrandingImageFormat Format, DateTimeOffset Modified, long Length)
{
    /// <summary>
    /// A word that changes with the file (its time and size): the version in its links, and its ETag.
    /// </summary>
    public string Version => $"{Modified.UtcTicks:x}-{Length:x}";
}
