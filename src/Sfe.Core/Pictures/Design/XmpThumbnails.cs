using System.Text;

namespace Otools.Net.Sfe.Core.Pictures.Design;

/// <summary>
/// The thumbnail Adobe programs write into a file's XMP metadata (XMP Specification Part 2, <c>xmp:Thumbnails</c>:
/// <c>xmpGImg:image</c>, a base64 JPEG): Illustrator files and many EPS files carry one, as plain text near their
/// start. Found by looking for the property's name in the bytes, without reading the PDF or PostScript around it.
/// </summary>
internal static class XmpThumbnails
{
    /// <summary>The property's name without its prefix (<c>xmpGImg</c>, <c>xapGImg</c> in older files).</summary>
    private static readonly byte[] Marker = "GImg:image"u8.ToArray();

    /// <summary>Base64 characters read at most: a 4 MB JPEG.</summary>
    private const int MaxBase64 = 6 << 20;

    /// <summary>
    /// The first thumbnail in the <paramref name="maxBytes"/> bytes from <paramref name="stream"/>'s position; null
    /// when there is none there, or it isn't a JPEG.
    /// </summary>
    public static byte[]? Find(Stream stream, long maxBytes)
    {
        var end = Math.Min(stream.Length, stream.Position + maxBytes);
        return StreamSearch.SkipPast(stream, Marker, end) ? ReadValue(stream) : null;
    }

    /// <summary>
    /// The value after the property's name (<c>&gt;…&lt;</c> as an element, <c>="…"</c> as an attribute), decoded;
    /// null when it isn't base64 of a JPEG.
    /// </summary>
    private static byte[]? ReadValue(Stream stream)
    {
        var terminator = stream.ReadByte() switch
        {
            '>' => '<',
            '=' => stream.ReadByte() is var quote and ('"' or '\'') ? quote : -1,
            _ => -1,
        };
        if (terminator < 0)
            return null;
        var text = new StringBuilder();
        var inEntity = false;
        // Entities and line breaks take room too: the value is read up to twice the base64 text allowed.
        for (var read = 0; read < 2 * MaxBase64 && text.Length <= MaxBase64; read++)
        {
            var next = stream.ReadByte();
            if (next < 0 || next == terminator)
                break;
            // Line breaks are written as "&#xA;": its letters are not part of the base64 text.
            if (next == '&')
                inEntity = true;
            else if (inEntity)
                inEntity = next != ';';
            else if (IsBase64(next))
                text.Append((char)next);
        }

        return Decode(text.ToString());
    }

    private static bool IsBase64(int c) =>
        c is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9') or '+' or '/' or '=';

    private static byte[]? Decode(string base64)
    {
        if (base64.Length == 0 || base64.Length > MaxBase64)
            return null;
        var padded = base64.TrimEnd('=');
        padded += new string('=', (4 - (padded.Length % 4)) % 4);
        try
        {
            var bytes = Convert.FromBase64String(padded);
            return bytes is [0xFF, 0xD8, ..] ? bytes : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
