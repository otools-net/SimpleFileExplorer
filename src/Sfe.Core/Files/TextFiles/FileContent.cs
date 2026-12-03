using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Files.TrashBin;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Files.TextFiles;

/// <summary>
/// Reads and writes the content of the library's files for the viewers and editors of the web client
/// (agents/docs/development/file-viewers-plan.md): one place for size limits, versions and saving in place, whatever
/// the format. The routes check rights and folder rules (overwriting: the rule of move/copy's Replace).
/// </summary>
public sealed partial class FileContent(
    LibraryPaths paths,
    ScanCoordinator scans,
    Trash trash,
    TrashPurge purge,
    DirectoryIndexer indexer,
    LibraryBrowser browser,
    ILogger<FileContent> logger
)
{
    /// <summary>
    /// Tries of a replace refused because the file is in use (an editor or a scan reading it), and the wait between
    /// them.
    /// </summary>
    private const int InUseAttempts = 3;
    private static readonly TimeSpan InUseDelay = TimeSpan.FromMilliseconds(250);

    /// <summary>How long an editing session keeps its "previous version already in the trash".</summary>
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(12);

    /// <summary>
    /// One overwrite at a time (they are rare; the version check and the replace must not interleave).
    /// </summary>
    private readonly SemaphoreSlim _writing = new(1, 1);

    /// <summary>
    /// Editing sessions (account, session, file) whose previous version is in the trash already, and since when.
    /// </summary>
    private readonly ConcurrentDictionary<(int? Account, string Session, string Path), DateTime> _kept = new();

    /// <summary>
    /// The content of <paramref name="full"/> when it is at most <paramref name="maxBytes"/> long. A file still being
    /// written (a log) is read as it is now; null when it is not there.
    /// </summary>
    public async Task<FileRead?> ReadAsync(string full, long maxBytes, CancellationToken cancellationToken)
    {
        if (TryOpenToRead(full) is not { } stream)
            return null;
        await using (stream)
        {
            var modified = File.GetLastWriteTimeUtc(full);
            var length = stream.Length;
            if (length > maxBytes)
                return new FileRead(null, null, length, modified);
            // It may grow while being read: read what fits, one byte more tells it went past the limit.
            var buffer = new byte[Math.Min(length + 1, maxBytes + 1)];
            var read = await ReadAtMostAsync(stream, buffer, cancellationToken);
            if (read > maxBytes)
                return new FileRead(null, null, read, modified);
            var bytes = read == buffer.Length ? buffer : buffer[..read];
            return new FileRead(bytes, FileVersion.Of(bytes, modified), read, modified);
        }
    }

    /// <summary>
    /// A part of a text file of any size (agents/docs/features/text-viewer.md, large files and logs): about
    /// <paramref name="length"/> bytes from <paramref name="offset"/>, or the last ones when it is negative, cut at
    /// whole lines (unless a line is longer than the part) and decoded in <paramref name="encoding"/>, or as the file's
    /// mark says, or as UTF-8 when the part is valid UTF-8 and else windows-1252. Null when the file is not there; a
    /// part with null text when it is binary.
    /// </summary>
    public async Task<TextPart?> ReadPartAsync(
        string full,
        long offset,
        int length,
        string? encoding,
        CancellationToken cancellationToken
    )
    {
        if (TryOpenToRead(full) is not { } stream)
            return null;
        await using (stream)
        {
            var modified = File.GetLastWriteTimeUtc(full);
            var size = stream.Length;
            var head = new byte[(int)Math.Min(size, TextCodec.BinaryProbe)];
            await stream.ReadExactlyAsync(head, cancellationToken);
            var (mark, markLength) = TextCodec.ByteOrderMark(head);
            var wide = (encoding ?? mark) is TextCodec.Utf16Le or TextCodec.Utf16Be;
            if (!wide && head.AsSpan(markLength).Contains((byte)0))
                return new TextPart(null, 0, 0, size, encoding ?? mark ?? TextCodec.Utf8, modified);

            var (start, end) = PartBounds(offset, length, size, markLength, wide);
            // Right after a line break (the end of the part before): it starts with a whole line already.
            var lineStart =
                start <= markLength || await FollowsLineBreakAsync(stream, start, encoding ?? mark, cancellationToken);
            var buffer = new byte[Math.Max(0, end - start)];
            stream.Position = start;
            var read = await ReadAtMostAsync(stream, buffer, cancellationToken);

            var (from, to) = TextParts.Cut(
                buffer.AsSpan(0, read),
                atStart: lineStart,
                atEnd: start + read >= size,
                encoding ?? mark
            );
            var bytes = buffer.AsSpan(from, to - from);
            var name = encoding
                ?? (mark is TextCodec.Utf8Bom ? TextCodec.Utf8 : mark)
                ?? (TextCodec.IsUtf8(bytes) ? TextCodec.Utf8 : TextCodec.Windows1252);
            return new TextPart(TextCodec.Read(bytes, name), start + from, start + to, size, name, modified);
        }
    }

    /// <summary>
    /// The version of <paramref name="full"/> now, without reading it when its size and time are those of
    /// <paramref name="known"/> (a check that it was not changed elsewhere, every few seconds). Null when it is not
    /// there.
    /// </summary>
    public async Task<FileVersion?> VersionAsync(string full, string? known, CancellationToken cancellationToken)
    {
        var info = new FileInfo(full);
        if (!info.Exists)
            return null;
        if (
            known is not null
            && known.StartsWith($"{info.Length:x}-{info.LastWriteTimeUtc.Ticks:x}-", StringComparison.Ordinal)
        )
        {
            return new FileVersion(known, info.Length, info.LastWriteTimeUtc);
        }

        try
        {
            return await FileVersion.OfFileAsync(full, cancellationToken);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    /// <summary>The file opened to read, others still writing it; null when it is not there.</summary>
    private static FileStream? TryOpenToRead(string full)
    {
        try
        {
            return new FileStream(
                full,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete,
                64 * 1024,
                useAsync: true
            );
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    /// <summary>Reads until <paramref name="buffer"/> is full or the stream ends: the bytes read.</summary>
    private static async Task<int> ReadAtMostAsync(Stream stream, byte[] buffer, CancellationToken cancellationToken)
    {
        var read = 0;
        int count;
        while (read < buffer.Length && (count = await stream.ReadAsync(buffer.AsMemory(read), cancellationToken)) > 0)
            read += count;
        return read;
    }

    /// <summary>
    /// Where a part starts and ends in the file: from <paramref name="offset"/> (the end when negative), never in the
    /// byte order mark, on whole characters of a UTF-16 file.
    /// </summary>
    private static (long Start, long End) PartBounds(long offset, int length, long size, int markLength, bool wide)
    {
        var start = offset < 0 ? Math.Max(markLength, size - length) : Math.Clamp(offset, markLength, size);
        var end = Math.Min(size, start + length);
        if (wide && (start - markLength) % 2 == 1)
            start++;
        if (wide && (end - markLength) % 2 == 1)
            end--;
        return (start, end);
    }

    /// <summary>The character before <paramref name="start"/> is a line break.</summary>
    private static async Task<bool> FollowsLineBreakAsync(
        FileStream stream,
        long start,
        string? encoding,
        CancellationToken cancellationToken
    )
    {
        var unit = encoding is TextCodec.Utf16Le or TextCodec.Utf16Be ? 2 : 1;
        var before = new byte[unit];
        stream.Position = start - unit;
        await stream.ReadExactlyAsync(before, cancellationToken);
        return encoding switch
        {
            TextCodec.Utf16Le => before is [(byte)'\n', 0],
            TextCodec.Utf16Be => before is [0, (byte)'\n'],
            _ => before is [(byte)'\n'],
        };
    }
}
