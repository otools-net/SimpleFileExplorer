using SharpCompress.Archives.SevenZip;
using SharpCompress.Readers;

namespace Otools.Net.Sfe.Core.Files.Compression;

/// <summary>
/// Reads an archive's list of entries and one entry's data, never unpacking anything else
/// (agents/docs/features/archive-reading.md). Zip goes through <see cref="ZipDirectory"/>; the others
/// through SharpCompress: its forward reader for rar and tars (headers spread over the file, constant memory), its
/// archive for 7z (whose header sits at the end and is read whole).
/// </summary>
public static partial class ArchiveReader
{
    private const int BufferSize = 1024 * 1024;

    /// <summary>
    /// The entries of the archive at <paramref name="fullPath"/>, in the archive's order, as they are read (a caller
    /// stops when it has enough). Errors of the archive come as <see cref="ArchiveException"/>.
    /// <paramref name="password"/> opens a 7z or rar whose list is encrypted (a zip's names are never encrypted). A 7z
    /// whose list is larger than
    /// <paramref name="maxSevenZipList"/> bytes is refused before it is read (<see cref="SevenZipList"/>).
    /// </summary>
    public static IEnumerable<ArchiveEntry> ReadEntries(
        string fullPath,
        ArchiveFormat format,
        CancellationToken cancel = default,
        string? password = null,
        long maxSevenZipList = SevenZipList.DefaultMaxMegabytes * 1024L * 1024
    ) =>
        format switch
        {
            ArchiveFormat.Zip => ReadZip(fullPath, cancel),
            ArchiveFormat.SevenZip => ReadSevenZip(fullPath, cancel, password, maxSevenZipList),
            ArchiveFormat.TarGzip or ArchiveFormat.TarBzip2 or ArchiveFormat.TarXz => ReadCompressedTar(
                fullPath,
                format,
                cancel
            ),
            _ => ReadForward(fullPath, format, cancel, password),
        };

    /// <summary>
    /// The data of <paramref name="entry"/> (as listed by <see cref="ReadEntries"/>), decrypted with
    /// <paramref name="password"/> when it is encrypted, held to its declared size. A solid 7z or rar, or a compressed
    /// tar, unpacks the entries before it to reach it: past <paramref name="maxSkipped"/> bytes of those (as declared,
    /// which is what the decoder produces), it is refused (<see cref="ArchiveException.TooFar"/>), before any is
    /// unpacked.
    /// </summary>
    public static Stream OpenEntry(
        string fullPath,
        ArchiveFormat format,
        ArchiveEntry entry,
        string? password = null,
        long maxSkipped = long.MaxValue,
        long maxSevenZipList = SevenZipList.DefaultMaxMegabytes * 1024L * 1024
    )
    {
        if (entry.Kind != ArchiveEntryKind.File)
            throw new ArchiveException("Only files of an archive have data.");
        if (entry.Encrypted && string.IsNullOrEmpty(password))
            throw new ArchiveException("This entry is protected by a password.", needsPassword: true);
        var stream = Open(fullPath);
        try
        {
            if (format == ArchiveFormat.Zip)
                return ZipDirectory.Locate(stream).OpenEntry(stream, entry, password);
            return Wrap(() =>
                format == ArchiveFormat.SevenZip
                    ? OpenSevenZip(stream, entry, password, maxSkipped, maxSevenZipList)
                    : OpenForward(stream, format, entry, password, maxSkipped)
            );
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    /// <summary>
    /// A stored, unencrypted file of a zip as a seekable slice of the archive (its data as it is, with no
    /// decompression: a video seeks in it); null for anything else (other formats, deflated or encrypted entries).
    /// </summary>
    public static Stream? OpenStored(string fullPath, ArchiveFormat format, ArchiveEntry entry)
    {
        if (format != ArchiveFormat.Zip || entry.Encrypted || entry.Method != 0)
            return null;
        var stream = Open(fullPath);
        try
        {
            if (ZipDirectory.Locate(stream).StoredRange(stream, entry) is not { } range)
            {
                stream.Dispose();
                return null;
            }
            return new SliceStream(stream, range.Start, range.Length);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Every entry of the archive in the archive's order, each with its data (files only), for extracting: one pass
    /// over the file, so a solid 7z or rar block is unpacked once whatever is taken from it. <paramref name="visit"/>
    /// reads the stream it is given (or not) before returning: the stream ends with the visit. <paramref name="read"/>
    /// is told how far into the archive's file the pass is, after each entry.
    /// </summary>
    public static void ReadThrough(
        string fullPath,
        ArchiveFormat format,
        string? password,
        Action<ArchiveEntry, Func<Stream>> visit,
        Action<long>? read = null,
        CancellationToken cancel = default,
        long maxSevenZipList = SevenZipList.DefaultMaxMegabytes * 1024L * 1024
    )
    {
        switch (format)
        {
            case ArchiveFormat.Zip:
                ReadThroughZip(fullPath, password, visit, read, cancel);
                break;
            case ArchiveFormat.SevenZip:
            {
                using var stream = Open(fullPath);
                SevenZipList.Check(stream, maxSevenZipList);
                using var archive = Wrap(() => SevenZipArchive.OpenArchive(stream, Options(password)));
                using var reader = Wrap(archive.ExtractAllEntries);
                ReadThroughReader(reader, password, visit, () => read?.Invoke(stream.Position), cancel);
                break;
            }
            case ArchiveFormat.TarGzip or ArchiveFormat.TarBzip2 or ArchiveFormat.TarXz:
            {
                using var file = Open(fullPath);
                using var tail = new TailStream(Decompress(file, format));
                using var reader = Wrap(() => ReaderFactory.OpenReader(tail, Options()));
                ReadThroughReader(reader, password, visit, () => read?.Invoke(file.Position), cancel);
                Wrap(() =>
                {
                    tail.CopyTo(Stream.Null);
                    return 0;
                });
                if (!tail.EndsWithTarMark)
                    throw CutOff();
                break;
            }
            default:
            {
                using var stream = Open(fullPath);
                using var reader = Wrap(() => ReaderFactory.OpenReader(stream, Options(password)));
                ReadThroughReader(reader, password, visit, () => read?.Invoke(stream.Position), cancel);
                if (format == ArchiveFormat.Tar && !EndsWithTarMark(stream))
                    throw CutOff();
                break;
            }
        }
    }

    /// <summary>
    /// A zip: its directory read from one handle, the entries' data from another (no seeking back and forth).
    /// </summary>
    private static void ReadThroughZip(
        string fullPath,
        string? password,
        Action<ArchiveEntry, Func<Stream>> visit,
        Action<long>? read,
        CancellationToken cancel
    )
    {
        using var list = Open(fullPath);
        using var data = Open(fullPath);
        var directory = ZipDirectory.Locate(list);
        foreach (var entry in directory.Read(list, cancel))
        {
            if (entry.Kind != ArchiveEntryKind.File)
            {
                visit(entry, NoData);
                continue;
            }
            Stream? opened = null;
            try
            {
                visit(entry, () =>
                    opened ??= Locked(entry, password) ?? directory.OpenEntry(new KeptOpen(data), entry, password)
                );
            }
            finally
            {
                opened?.Dispose();
            }
            read?.Invoke(data.Position);
        }
    }

    private static void ReadThroughReader(
        IReader reader,
        string? password,
        Action<ArchiveEntry, Func<Stream>> visit,
        Action read,
        CancellationToken cancel
    )
    {
        for (var index = 0L; Wrap(reader.MoveToNextEntry); index++)
        {
            cancel.ThrowIfCancellationRequested();
            var entry = Map(reader.Entry, index);
            if (entry.Kind != ArchiveEntryKind.File)
            {
                visit(entry, NoData);
                continue;
            }
            Stream? opened = null;
            try
            {
                // Errors of the data (a wrong password, a damaged block) come out of SharpCompress as it is read.
                visit(entry, () =>
                    opened ??= Locked(entry, password)
                        ?? Bounded(new WrappedErrors(Wrap(reader.OpenEntryStream)), entry, null)
                );
            }
            finally
            {
                opened?.Dispose();
            }
            read();
        }
    }

    private static Stream NoData() => throw new ArchiveException("Only files of an archive have data.");

    /// <summary>
    /// An encrypted entry opened without a password: refused (only when it is taken, not when it is passed).
    /// </summary>
    private static Stream? Locked(ArchiveEntry entry, string? password) =>
        entry.Encrypted && string.IsNullOrEmpty(password)
            ? throw new ArchiveException("This entry is protected by a password.", needsPassword: true)
            : null;

    private static ArchiveEntry Map(SharpCompress.Common.IEntry entry, long index)
    {
        var kind =
            entry.IsDirectory ? ArchiveEntryKind.Folder
            : !string.IsNullOrEmpty(entry.LinkTarget) ? ArchiveEntryKind.Link
            : ArchiveEntryKind.File;
        return new ArchiveEntry(
            entry.Key ?? "",
            kind,
            entry.Size,
            entry.CompressedSize,
            entry.LastModifiedTime,
            entry.IsEncrypted,
            index
        );
    }

    private static ReaderOptions Options(string? password = null) =>
        new() { LeaveStreamOpen = true, Password = string.IsNullOrEmpty(password) ? null : password };

    private static FileStream Open(string fullPath) =>
        new(
            fullPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete,
            BufferSize,
            FileOptions.SequentialScan
        );

    /// <summary>
    /// SharpCompress' own errors (format, password, cut-off file) as one <see cref="ArchiveException"/>.
    /// </summary>
    private static T Wrap<T>(Func<T> read)
    {
        try
        {
            return read();
        }
        catch (Exception error)
            when (error is not (ArchiveException or OperationCanceledException or OutOfMemoryException))
        {
            var password =
                error.GetType().Name.Contains("Password", StringComparison.OrdinalIgnoreCase)
                || error.GetType().Name.Contains("Crypt", StringComparison.OrdinalIgnoreCase)
                || error.Message.Contains("password", StringComparison.OrdinalIgnoreCase);
            throw new ArchiveException(
                password
                    ? "The archive is protected by a password."
                    : "The archive can't be read: it is broken, cut off or of a kind SFE doesn't read.",
                error,
                password
            );
        }
    }
}
