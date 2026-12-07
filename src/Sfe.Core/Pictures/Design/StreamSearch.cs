namespace Otools.Net.Sfe.Core.Pictures.Design;

/// <summary>Bytes looked for in a stream, a chunk at a time (never the whole file in memory).</summary>
internal static class StreamSearch
{
    private const int ChunkBytes = 1 << 20;

    /// <summary>
    /// Moves <paramref name="stream"/> just past the first <paramref name="marker"/> before <paramref name="end"/>.
    /// </summary>
    /// <returns>False when there is none (the stream is then at <paramref name="end"/> or the file's end).</returns>
    public static bool SkipPast(Stream stream, ReadOnlySpan<byte> marker, long end)
    {
        end = Math.Min(end, stream.Length);
        var buffer = new byte[ChunkBytes + marker.Length];
        var kept = 0;
        while (stream.Position < end)
        {
            var start = stream.Position - kept;
            var read = stream.Read(buffer, kept, (int)Math.Min(ChunkBytes, end - stream.Position));
            if (read <= 0)
                return false;
            var filled = kept + read;
            var found = buffer.AsSpan(0, filled).IndexOf(marker);
            if (found >= 0)
            {
                stream.Position = start + found + marker.Length;
                return true;
            }

            // The last bytes are kept: the marker may straddle two chunks.
            kept = Math.Min(marker.Length - 1, filled);
            buffer.AsSpan(filled - kept, kept).CopyTo(buffer);
        }

        return false;
    }
}
