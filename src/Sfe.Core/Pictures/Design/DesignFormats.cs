namespace Otools.Net.Sfe.Core.Pictures.Design;

/// <summary>
/// The design files SFE makes a thumbnail of (agents/docs/features/design-files.md): Photoshop documents (their
/// composite picture, else the thumbnail Photoshop saved in them), Illustrator and EPS files (the preview saved in
/// them) and SVG drawings (drawn by ffmpeg's librsvg reader, when it has one, from a cleaned copy).
/// </summary>
public static class DesignFormats
{
    private static readonly HashSet<string> Photoshop = new(["psd", "psb"], StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> Illustrator = new(["ai"], StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> Eps = new(["eps", "epsf"], StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> Svg = new(["svg"], StringComparer.OrdinalIgnoreCase);

    /// <param name="extension">With or without the leading dot.</param>
    public static bool IsPhotoshop(string? extension) => Photoshop.Contains(Bare(extension));

    /// <param name="extension">With or without the leading dot.</param>
    public static bool IsIllustrator(string? extension) => Illustrator.Contains(Bare(extension));

    /// <param name="extension">With or without the leading dot.</param>
    public static bool IsEps(string? extension) => Eps.Contains(Bare(extension));

    /// <param name="extension">With or without the leading dot.</param>
    public static bool IsSvg(string? extension) => Svg.Contains(Bare(extension));

    /// <summary>A design file SFE looks for a picture in.</summary>
    public static bool IsDesign(string? extension) =>
        IsPhotoshop(extension) || IsIllustrator(extension) || IsEps(extension) || IsSvg(extension);

    /// <summary>
    /// A design file the viewer shows through the server's picture (<see cref="ShownPictures"/>): all but SVG, which
    /// the viewer shows as the text it is.
    /// </summary>
    public static bool HasShownPicture(string? extension) => IsDesign(extension) && !IsSvg(extension);

    private static string Bare(string? extension) => (extension ?? string.Empty).TrimStart('.');
}
