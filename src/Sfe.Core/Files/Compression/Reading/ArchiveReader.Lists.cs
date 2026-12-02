using SharpCompress.Archives.SevenZip;
using SharpCompress.Readers;

namespace Otools.Net.Sfe.Core.Files.Compression.Reading;

/// <summary>Reading the list of an archive's entries, by format.</summary>
public static partial class ArchiveReader
{
    private static IEnumerable<ArchiveEntry> ReadZip(string fullPath, CancellationToken cancel)
    {
        using var stream = Open(fullPath);
        var directory = ZipDirectory.Locate(stream);
        foreach (var entry in directory.Read(stream, cancel))
            yield return entry;
    }

    private static IEnumerable<ArchiveEntry> ReadSevenZip(
        string fullPath,
        CancellationToken cancel,
        string? password,
        long maxList
    )
    {
        using var stream = Open(fullPath);
        SevenZipList.Check(stream, maxList);
        using var archive = Wrap(() => SevenZipArchive.OpenArchive(stream, Options(password)));
        using var entries = Wrap(() => archive.Entries.GetEnumerator());
        for (var index = 0L; Wrap(entries.MoveNext); index++)
        {
            cancel.ThrowIfCancellationRequested();
            yield return Map(entries.Current, index);
        }
    }

    private static IEnumerable<ArchiveEntry> ReadForward(
        string fullPath,
        ArchiveFormat format,
        CancellationToken cancel,
        string? password
    )
    {
        using var stream = Open(fullPath);
        using var reader = Wrap(() => ReaderFactory.OpenReader(stream, Options(password)));
        for (var index = 0L; Wrap(reader.MoveToNextEntry); index++)
        {
            cancel.ThrowIfCancellationRequested();
            yield return Map(reader.Entry, index);
        }
        if (format == ArchiveFormat.Tar && !EndsWithTarMark(stream))
            throw CutOff();
    }

    /// <summary>
    /// A compressed tar, decompressed here rather than by SharpCompress: a gzip cut short just ends there (no error,
    /// checked 2026-10-26), so the tar's own end mark, seen through <see cref="TailStream"/>, tells a whole list from
    /// the first part of one.
    /// </summary>
    private static IEnumerable<ArchiveEntry> ReadCompressedTar(
        string fullPath,
        ArchiveFormat format,
        CancellationToken cancel
    )
    {
        using var file = Open(fullPath);
        using var tail = new TailStream(Decompress(file, format));
        using var reader = Wrap(() => ReaderFactory.OpenReader(tail, Options()));
        for (var index = 0L; Wrap(reader.MoveToNextEntry); index++)
        {
            cancel.ThrowIfCancellationRequested();
            yield return Map(reader.Entry, index);
        }
        // What follows the end mark is padding: reading it to the end is cheap.
        Wrap(() =>
        {
            tail.CopyTo(Stream.Null);
            return 0;
        });
        if (!tail.EndsWithTarMark)
            throw CutOff();
    }

    private static Stream Decompress(FileStream file, ArchiveFormat format) =>
        format switch
        {
            ArchiveFormat.TarGzip => new System.IO.Compression.GZipStream(
                file,
                System.IO.Compression.CompressionMode.Decompress
            ),
            ArchiveFormat.TarBzip2 => SharpCompress.Compressors.BZip2.BZip2Stream.Create(
                file,
                SharpCompress.Compressors.CompressionMode.Decompress,
                decompressConcatenated: true,
                leaveOpen: false,
                tolerateTruncatedStream: false
            ),
            _ => new SharpCompress.Compressors.Xz.XZStream(file),
        };

    /// <summary>
    /// A whole tar ends with two zero blocks (then zeros to its record size): its length is whole blocks.
    /// </summary>
    private static bool EndsWithTarMark(FileStream stream)
    {
        var length = stream.Length;
        if (length < 1024 || length % 512 != 0)
            return false;
        var end = new byte[1024];
        stream.Position = length - end.Length;
        stream.ReadExactly(end);
        return !end.AsSpan().ContainsAnyExcept((byte)0);
    }

    private static void TooFar(long skipped, long maxSkipped)
    {
        if (skipped > maxSkipped)
        {
            throw new ArchiveException(
                $"To reach this file the archive would unpack {skipped / (1024 * 1024):N0} MB before it (it is packed "
                    + $"together with them): extract it, or download the archive."
            )
            {
                TooFar = true,
            };
        }
    }

    private static ArchiveException CutOff() =>
        new(
            "The archive ends without its end mark: it is cut off or broken. Only the entries before the break are "
                + "listed."
        );
}
