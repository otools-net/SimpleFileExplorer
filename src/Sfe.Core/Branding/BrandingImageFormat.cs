namespace Otools.Net.Sfe.Core.Branding;

/// <param name="Extension">The file's extension, without its dot.</param>
/// <param name="ContentType">The type the picture is served with.</param>
public sealed record BrandingImageFormat(string Extension, string ContentType)
{
    /// <summary>PNG.</summary>
    public static readonly BrandingImageFormat Png = new("png", "image/png");

    /// <summary>JPEG.</summary>
    public static readonly BrandingImageFormat Jpeg = new("jpg", "image/jpeg");

    /// <summary>WebP.</summary>
    public static readonly BrandingImageFormat WebP = new("webp", "image/webp");

    /// <summary>Every format accepted, in the order the files are looked for.</summary>
    public static readonly IReadOnlyList<BrandingImageFormat> All = [Png, Jpeg, WebP];
}
