using Otools.Net.Sfe.Core.Files.Compression.Streams;
using SharpCompress.Archives.SevenZip;
using SharpCompress.Readers;

namespace Otools.Net.Sfe.Core.Files.Compression.Reading;

/// <summary>Opening one entry of a 7z or of an archive read forward (tar, rar).</summary>
public static partial class ArchiveReader
{
    private static Stream OpenSevenZip(
        FileStream stream,
        ArchiveEntry entry,
        string? password,
        long maxSkipped,
        long maxList
    )
    {
        SevenZipList.Check(stream, maxList);
        var archive = SevenZipArchive.OpenArchive(stream, Options(password));
        try
        {
            // What the decoder unpacks first: the files before it in its block (IsSolid: shares the previous one's
            // block).
            var skipped = 0L;
            var index = 0L;
            SharpCompress.Archives.IArchiveEntry? found = null;
            foreach (var candidate in archive.Entries)
            {
                if (index++ == entry.Locator)
                {
                    found = candidate;
                    break;
                }
                if (candidate.IsDirectory || candidate.Size <= 0)
                    continue;
                skipped = (candidate.IsSolid ? skipped : 0) + candidate.Size;
            }
            if (found is null)
                throw new ArchiveException("The entry is no longer in the archive.");
            TooFar(found.IsSolid ? skipped : 0, maxSkipped);
            return Bounded(found.OpenEntryStream(), entry, new Owner(archive, stream));
        }
        catch
        {
            archive.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Rar and tars have no index: the reader walks to the entry, skipping the others' data (unpacked in a compressed
    /// tar and a solid rar, passed over in a plain tar and another rar).
    /// </summary>
    private static Stream OpenForward(
        FileStream stream,
        ArchiveFormat format,
        ArchiveEntry entry,
        string? password,
        long maxSkipped
    )
    {
        var reader = ReaderFactory.OpenReader(stream, Options(password));
        try
        {
            // The reader marks every file of a solid rar solid, the first too.
            bool Unpacked(SharpCompress.Common.IEntry current) =>
                format == ArchiveFormat.Rar ? current.IsSolid : format != ArchiveFormat.Tar;
            var skipped = 0L;
            for (var index = 0L; ; index++)
            {
                if (!reader.MoveToNextEntry())
                    throw new ArchiveException("The entry is no longer in the archive.");
                if (index == entry.Locator)
                    break;
                // Checked before the next move unpacks this one's data.
                if (Unpacked(reader.Entry) && !reader.Entry.IsDirectory)
                    TooFar(skipped += Math.Max(reader.Entry.Size, 0), maxSkipped);
            }
            if (!Unpacked(reader.Entry))
                skipped = 0;
            TooFar(skipped, maxSkipped);
            return Bounded(reader.OpenEntryStream(), entry, new Owner(reader, stream));
        }
        catch
        {
            reader.Dispose();
            throw;
        }
    }

    private static Stream Bounded(Stream data, ArchiveEntry entry, IDisposable? owner) =>
        new DeclaredSizeStream(data, entry.Size, owner);
}
