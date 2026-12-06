namespace Otools.Net.Sfe.Core.Pictures.Office;

/// <summary>
/// The office documents whose thumbnail SFE takes from the picture their program saved in them
/// (agents/docs/features/office-previews.md): Office Open XML (Word, Excel, PowerPoint) and OpenDocument (LibreOffice
/// Writer, Calc, Impress). Both are zips.
/// </summary>
public static class OfficeFormats
{
    /// <summary>Office Open XML (ECMA-376): the thumbnail is a part the package's relationships name.</summary>
    private static readonly HashSet<string> OpenXml = new(
        ["docx", "docm", "xlsx", "xlsm", "pptx", "pptm"],
        StringComparer.OrdinalIgnoreCase
    );

    /// <summary>OpenDocument (ISO/IEC 26300): the thumbnail is <c>Thumbnails/thumbnail.png</c>.</summary>
    private static readonly HashSet<string> OpenDocument = new(["odt", "ods", "odp"], StringComparer.OrdinalIgnoreCase);

    /// <param name="extension">With or without the leading dot.</param>
    public static bool IsOpenXml(string? extension) => OpenXml.Contains(Bare(extension));

    /// <param name="extension">With or without the leading dot.</param>
    public static bool IsOpenDocument(string? extension) => OpenDocument.Contains(Bare(extension));

    /// <summary>An office document SFE looks for a thumbnail in.</summary>
    public static bool IsOffice(string? extension) => IsOpenXml(extension) || IsOpenDocument(extension);

    private static string Bare(string? extension) => (extension ?? string.Empty).TrimStart('.');
}
