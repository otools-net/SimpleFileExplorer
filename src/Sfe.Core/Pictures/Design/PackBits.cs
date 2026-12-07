namespace Otools.Net.Sfe.Core.Pictures.Design;

/// <summary>
/// PackBits run-length decoding (Apple Technical Note TN1023, used by Photoshop and TIFF): a header byte n, then
/// n + 1 literal bytes (0 to 127) or one byte repeated 1 − n times (−1 to −127); −128 is skipped.
/// </summary>
internal static class PackBits
{
    /// <summary>
    /// Decodes <paramref name="source"/> into <paramref name="row"/>. Never writes past it nor reads past the source:
    /// a damaged row leaves the rest of <paramref name="row"/> zero.
    /// </summary>
    public static void Decode(ReadOnlySpan<byte> source, Span<byte> row)
    {
        row.Clear();
        var at = 0;
        var written = 0;
        while (at < source.Length && written < row.Length)
        {
            var header = (sbyte)source[at++];
            if (header >= 0)
            {
                var count = Math.Min(Math.Min(header + 1, source.Length - at), row.Length - written);
                source.Slice(at, count).CopyTo(row[written..]);
                at += header + 1;
                written += count;
            }
            else if (header != -128 && at < source.Length)
            {
                var count = Math.Min(1 - header, row.Length - written);
                row.Slice(written, count).Fill(source[at++]);
                written += count;
            }
        }
    }
}
