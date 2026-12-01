using System.Text;

namespace Otools.Net.Sfe.Core.Files.Compression;

/// <summary>
/// Writes an archive's entries (all, or those chosen) into a folder (agents/docs/features/archive-extraction.md): one
/// pass in the archive's order (<see cref="ArchiveReader.ReadThrough"/>). Every name goes through
/// <see cref="ArchiveEntryNames.Split"/> and <see cref="FileNames.Check"/>, every path is checked to stay inside the
/// folder, links are never made, each file is held to its declared size and its checksum; what can't be written is
/// left out and listed, never written elsewhere or under another name.
/// </summary>
public static class ArchiveExtractor
{
    /// <summary>Entries left out that are listed by name.</summary>
    public const int KeptLeftOut = 1000;

    private const int BufferSize = 1 << 20;

    /// <summary>
    /// Extracts <paramref name="archive"/> into the folder <paramref name="into"/> (which exists). A wrong or missing
    /// password throws (<see cref="ArchiveException.NeedsPassword"/>), as do the disk's errors; the caller removes what
    /// was written.
    /// </summary>
    /// <param name="chosen">
    /// Paths inside the archive (segments joined by <c>/</c>, as the catalog gives them) to extract with what is below
    /// them, each written from its own name (a chosen <c>a/b</c> is written as <c>b</c>); null: everything.
    /// </param>
    /// <param name="reserve">Told each file's declared size before it is written: throws when the disk can't take
    /// it.</param>
    /// <param name="read">How far into the archive's file the pass is.</param>
    /// <param name="written">Bytes written, as they are.</param>
    public static ExtractResult Extract(
        string archive,
        ArchiveFormat format,
        string? password,
        string into,
        IReadOnlyCollection<string>? chosen,
        ExtractLimits limits,
        Action<long>? reserve = null,
        Action<long>? read = null,
        Action<long>? written = null,
        CancellationToken cancel = default
    )
    {
        var extraction = new Extraction
        {
            Archive = archive,
            Format = format,
            Root = Path.GetFullPath(into).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            Limits = limits,
            Picked = chosen is null ? null : new HashSet<string>(chosen, StringComparer.OrdinalIgnoreCase),
            PickedDepth = chosen is null || chosen.Count == 0 ? 0 : chosen.Max(path => path.Count(c => c == '/') + 1),
            Reserve = reserve,
            Written = written,
            Cancel = cancel,
        };
        try
        {
            ArchiveReader.ReadThrough(archive, format, password, extraction.Take, read, cancel, limits.MaxSevenZipList);
        }
        catch (Stop stop)
        {
            extraction.Result.Stopped = stop.Message;
        }
        catch (ArchiveException error) when (!error.NeedsPassword)
        {
            // The archive breaks here (cut off, damaged): what was written before is whole.
            extraction.Result.Stopped = $"{error.Message} The extraction stopped there.";
        }
        return extraction.Result;
    }

    /// <summary>
    /// Where the entry's path starts being written: the index of the chosen item it is (or is below), so it is written
    /// from that item's own name; -1 when it is not chosen.
    /// </summary>
    private static int PickedAt(string[] segments, HashSet<string> picked, int pickedDepth)
    {
        var path = new StringBuilder();
        for (var i = 0; i < segments.Length && i < pickedDepth; i++)
        {
            if (i > 0)
                path.Append('/');
            path.Append(segments[i]);
            if (picked.Contains(path.ToString()))
                return i;
        }
        return -1;
    }

    private static void SetTime(string full, DateTime? time)
    {
        if (time is not { } value || value.Year < 1980)
            return;
        try
        {
            // Zips keep local times (no zone): read as the server's.
            var utc = value.Kind == DateTimeKind.Utc ? value : value.ToUniversalTime();
            File.SetLastWriteTimeUtc(full, utc);
        }
        catch (Exception error) when (error is ArgumentException or IOException or UnauthorizedAccessException)
        {
            // A time the system refuses: the file keeps the time it was written.
        }
    }

    /// <summary>One extraction: what it was asked, what it wrote and left out, each entry's way in.</summary>
    private sealed class Extraction
    {
        public required string Archive { get; init; }
        public required ArchiveFormat Format { get; init; }

        /// <summary>The folder written into, full, without a separator at its end.</summary>
        public required string Root { get; init; }
        public required ExtractLimits Limits { get; init; }

        /// <summary>The paths chosen (null: everything) and the most segments one of them has.</summary>
        public HashSet<string>? Picked { get; init; }
        public int PickedDepth { get; init; }
        public Action<long>? Reserve { get; init; }
        public Action<long>? Written { get; init; }
        public CancellationToken Cancel { get; init; }
        public ExtractResult Result { get; } = new();

        private readonly byte[] _buffer = new byte[BufferSize];
        private long _seen;

        /// <summary>One entry of the pass: counted, its name split, written when chosen.</summary>
        public void Take(ArchiveEntry entry, Func<Stream> open)
        {
            if (++_seen > Limits.MaxEntries)
            {
                throw new Stop(
                    $"The archive holds more than {Limits.MaxEntries:N0} entries: the extraction stopped there."
                );
            }
            // A .gz (or .bz2, .xz) of one file: the file is the archive's name without its extension.
            string? refused = null;
            var segments =
                Format == ArchiveFormat.Single
                    ? [Path.GetFileNameWithoutExtension(Archive)]
                    : ArchiveEntryNames.Split(entry.Name, Limits.MaxDepth, out refused);
            if (segments is null)
            {
                if (Picked is null)
                    Result.Leave(entry.Name, refused ?? "the name is refused");
                return;
            }
            var start = 0;
            if (Picked is not null && (start = PickedAt(segments, Picked, PickedDepth)) < 0)
                return;
            Write(entry, segments, start, open);
        }

        private void Write(ArchiveEntry entry, string[] segments, int start, Func<Stream> open)
        {
            var shown = string.Join('/', segments);
            if (PathOf(segments, start, shown) is not { } full)
                return;
            switch (entry.Kind)
            {
                case ArchiveEntryKind.Link:
                    Result.Leave(shown, "a link: links are never made");
                    return;
                case ArchiveEntryKind.Other:
                    Result.Leave(shown, "neither a file nor a folder");
                    return;
                case ArchiveEntryKind.Folder:
                    // Its time isn't kept: the files written into it change it anyway.
                    if (MakeFolder(full, shown))
                        Result.Folders++;
                    return;
            }
            if (entry.Packed > 0 && entry.Size / (double)entry.Packed > Limits.MaxCompressionRatio)
            {
                Result.Leave(shown, $"it claims to be more than {Limits.MaxCompressionRatio:N0} times its packed size");
                return;
            }
            if (!MakeFolder(Path.GetDirectoryName(full)!, shown))
                return;
            if (File.Exists(full) || Directory.Exists(full))
            {
                Result.Leave(shown, "an entry of the same name was extracted before it");
                return;
            }
            Reserve?.Invoke(Math.Max(0, entry.Size));
            if (!Copy(entry, full, shown, open))
                return;
            SetTime(full, entry.Time);
            Result.Files++;
            Result.Bytes += Math.Max(0, entry.Size);
        }

        /// <summary>
        /// Where the entry is written, from its segments at <paramref name="start"/>; null when its names or its path
        /// leave it out (listed).
        /// </summary>
        private string? PathOf(string[] segments, int start, string shown)
        {
            foreach (var segment in segments.AsSpan(start))
            {
                if (FileNames.Check(segment, Limits.PortableNames) is { } wrong)
                    return LeftOut(shown, wrong.TrimEnd('.'));
            }

            var full = Path.Combine([Root, .. segments[start..]]);
            // Checked names can't leave the folder; checked again whatever comes.
            if (!full.StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                return LeftOut(shown, "it would be written outside of the folder");
            if (Limits.MaxFullPath is { } max && full.Length > max)
                return LeftOut(shown, $"its path would be longer than the {max} characters the index keeps");
            return full;
        }

        private string? LeftOut(string shown, string reason)
        {
            Result.Leave(shown, reason);
            return null;
        }

        /// <summary>
        /// Writes the entry's data into <paramref name="full"/> (a new file); false when the entry turned out broken
        /// (the file removed, the entry listed). A wrong password and the disk's errors throw.
        /// </summary>
        private bool Copy(ArchiveEntry entry, string full, string shown, Func<Stream> open)
        {
            var output = new FileStream(full, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize);
            try
            {
                using (output)
                using (var data = open())
                {
                    int count;
                    while ((count = data.Read(_buffer)) > 0)
                    {
                        Cancel.ThrowIfCancellationRequested();
                        output.Write(_buffer, 0, count);
                        Written?.Invoke(count);
                    }
                }
                return true;
            }
            catch (Exception error)
            {
                File.Delete(full);
                // A protected entry that doesn't decrypt: the password is wrong (not one damaged file among others).
                if (error is ArchiveException { NeedsPassword: true } || (error is ArchiveException && entry.Encrypted))
                    throw new ArchiveException("That password doesn't open this archive.", error, needsPassword: true);
                if (error is not ArchiveException)
                    throw;
                Result.Leave(shown, error.Message.TrimEnd('.'));
                return false;
            }
        }

        // Folders on the way (their own entries may come later, or never); a file in the way leaves the entry out.
        private bool MakeFolder(string folder, string shown)
        {
            try
            {
                Directory.CreateDirectory(folder);
                return true;
            }
            catch (IOException) when (FileInTheWay(folder))
            {
                Result.Leave(shown, "a file of the same name as one of its folders was extracted before it");
                return false;
            }
        }

        private bool FileInTheWay(string folder)
        {
            for (var at = folder; at.Length > Root.Length; at = Path.GetDirectoryName(at)!)
            {
                if (File.Exists(at))
                    return true;
            }

            return false;
        }
    }

    /// <summary>The extraction stops before the archive's end (not an error of the archive).</summary>
    private sealed class Stop(string message) : Exception(message);
}
