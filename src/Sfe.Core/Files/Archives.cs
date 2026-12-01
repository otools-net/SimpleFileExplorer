using System.IO.Compression;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files.Compression;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Search;

namespace Otools.Net.Sfe.Core.Files;

/// <summary>
/// Several files and folders downloaded as one zip (agents/docs/features/archives.md), written straight to the response
/// while the files are read: no temporary file, nothing held in memory but the zip's directory. Media and other
/// compressed files are stored as they are, text is compressed. Links are never followed, the server's files and work
/// folders never included, and each folder is checked against the downloader's access on the way.
/// </summary>
public sealed partial class Archives(
    IDbContextFactory<SfeDbContext> dbFactory,
    LibraryPaths paths,
    IOptionsMonitor<SfeOptions> options,
    ILogger<Archives> logger
)
{
    /// <summary>Items one zip may name (the folders among them bring everything inside them).</summary>
    public const int MaxItems = 10_000;

    /// <summary>The paths left out listed at most in the zip's note.</summary>
    public const int MaxLeftOutListed = 1000;

    /// <summary>Name of the note added to the zip when something was left out.</summary>
    public const string LeftOutEntry = "SFE - left out.txt";

    internal const int CopyBuffer = 1024 * 1024;

    /// <summary>The zip's largest size in bytes, 0 when unlimited.</summary>
    public long MaxBytes => Math.Max(0, options.CurrentValue.Files.MaxArchiveMegabytes) * 1024L * 1024;

    /// <summary>
    /// Checks the items chosen: each must exist, be seen and downloadable, outside the server's files. Items inside a
    /// folder also chosen are dropped (the folder brings them); two items of the same name (from a search) get
    /// ` (2)`.
    /// </summary>
    public ArchivePlanResult Plan(IReadOnlyList<string?>? chosen, IArchiveAccess access)
    {
        if (chosen is not { Count: > 0 and <= MaxItems })
            return ArchivePlanResult.Fail(FileOperationStatus.Invalid, $"Choose 1 to {MaxItems:N0} items.");

        var found = new List<(string Path, string Full, bool IsFolder)>();
        var seen = new HashSet<string>(LibraryPaths.PathComparer);
        foreach (var raw in chosen)
        {
            if (
                LibraryPaths.NormalizeRelative(raw) is not { } normalized
                || !paths.TryResolve(normalized, out var full)
            )
            {
                return ArchivePlanResult.Fail(FileOperationStatus.NotFound, "An item was not found.");
            }

            var isFolder = Directory.Exists(full);
            if ((!isFolder && !File.Exists(full)) || access.IsProtected(full))
                return ArchivePlanResult.Fail(FileOperationStatus.NotFound, "An item was not found.");
            var path = paths.ToRelative(full)!;
            switch (access.Check(path))
            {
                case ArchiveVerdict.Hidden:
                    return ArchivePlanResult.Fail(FileOperationStatus.NotFound, "An item was not found.");
                case ArchiveVerdict.Refused:
                    return ArchivePlanResult.Fail(
                        FileOperationStatus.Forbidden,
                        $"You may not download “{Path.GetFileName(full)}”."
                    );
            }
            if (seen.Add(path))
                found.Add((path, full, isFolder));
        }

        // Inside a folder chosen too: already in it.
        var folders = found.Where(f => f.IsFolder).Select(f => f.Path).ToList();
        found.RemoveAll(item => folders.Any(folder => folder != item.Path && IsInside(item.Path, folder)));

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var items = new List<ArchiveItem>(found.Count);
        foreach (var (path, full, isFolder) in found)
        {
            var name = EntryName(path.Length == 0 ? paths.RootName : Path.GetFileName(full));
            var unique = name;
            for (var n = 2; !names.Add(unique); n++)
            {
                unique = isFolder
                    ? $"{name} ({n})"
                    : $"{Path.GetFileNameWithoutExtension(name)} ({n}){Path.GetExtension(name)}";
            }

            items.Add(new ArchiveItem(path, full, LibraryPaths.RealPath(full), isFolder, unique));
        }
        return new ArchivePlanResult(FileOperationStatus.Done, new ArchivePlan(items, FileName(items)), null);
    }

    /// <summary>
    /// The size of what the plan holds as the index knows it (a folder not indexed counts nothing), to refuse a zip
    /// larger than <see cref="MaxBytes"/> before it starts. Only called when there is a limit: it sums the folders'
    /// files.
    /// </summary>
    public async Task<long> IndexedSizeAsync(ArchivePlan plan, CancellationToken cancellationToken = default)
    {
        long total = 0;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        foreach (var item in plan.Items)
        {
            if (!item.IsFolder)
            {
                total += new FileInfo(item.FullPath).Length;
            }
            else
            {
                total += await db
                    .Files.AsNoTracking()
                    .Where(SearchPredicateBuilder.InTree<FileEntry>(db, f => f.FullName, item.FullPath))
                    .SumAsync(f => (long?)f.Size, cancellationToken)
                    ?? 0;
            }
        }
        return total;
    }

    /// <summary>
    /// Writes the zip of <paramref name="plan"/> to <paramref name="output"/> (which need not seek). Folders are walked
    /// as they are now, checked against <paramref name="access"/> at each one: hidden folders are left out silently,
    /// links, unreadable files and folders not downloadable are named in <see cref="LeftOutEntry"/>.
    /// </summary>
    /// <exception cref="ArchiveTooLargeException">The zip passes <see cref="MaxBytes"/>: the output is
    /// incomplete.</exception>
    public async Task<ArchiveSummary> WriteAsync(
        ArchivePlan plan,
        Stream output,
        IArchiveAccess access,
        CancellationToken cancellationToken = default
    )
    {
        var zip = await ZipArchive.CreateAsync(
            output,
            ZipArchiveMode.Create,
            leaveOpen: true,
            entryNameEncoding: null,
            cancellationToken
        );
        await using (zip)
        {
            return await WalkAsync(
                plan,
                new DownloadTarget(zip, cancellationToken),
                access,
                MaxBytes,
                null,
                cancellationToken
            );
        }
    }

    /// <summary>
    /// Writes the zip of <paramref name="plan"/> with SFE's own writer (a compression into the library, at the level
    /// and with the password of <paramref name="writer"/>): the same walk as <see cref="WriteAsync"/>, with no size
    /// limit but the disk's. <paramref name="read"/> is told the bytes read, <paramref name="written"/> the zip's
    /// length after each file. The caller finishes the writer.
    /// </summary>
    public Task<ArchiveSummary> CompressAsync(
        ArchivePlan plan,
        ZipWriter writer,
        CompressOptions options,
        IArchiveAccess access,
        Action<int>? read = null,
        Action<long>? written = null,
        CancellationToken cancellationToken = default
    ) =>
        WalkAsync(
            plan,
            new CompressTarget(writer, options, read, written, cancellationToken),
            access,
            0,
            options.Exclude,
            cancellationToken
        );

    private async Task<ArchiveSummary> WalkAsync(
        ArchivePlan plan,
        IZipTarget target,
        IArchiveAccess access,
        long maxBytes,
        string? exclude,
        CancellationToken cancellationToken
    )
    {
        var writer = new Writer(target, access, maxBytes, exclude, logger, cancellationToken);
        foreach (var item in plan.Items)
        {
            if (item.IsFolder)
                await writer.AddFolderAsync(item.FullPath, item.RealPath, item.Path, item.EntryName);
            else if (exclude is null || !LibraryPaths.PathComparer.Equals(item.RealPath, exclude))
                await writer.AddFileAsync(item.FullPath, item.Path, item.EntryName);
        }
        if (writer.LeftOut.Count > 0)
            await writer.AddNoteAsync();
        return new ArchiveSummary(writer.Files, writer.Bytes, writer.LeftOut);
    }

    /// <summary>
    /// A file or folder name as a zip entry: a backslash (a plain character on Linux) would be a folder on Windows.
    /// </summary>
    internal static string EntryName(string name) => name.Replace('\\', '_');

    /// <summary>
    /// The zip's name: its only item's, else the folder they are in (the library's name for the root, or for several
    /// folders).
    /// </summary>
    private string FileName(IReadOnlyList<ArchiveItem> items)
    {
        if (items.Count == 1)
        {
            return (items[0].IsFolder ? items[0].EntryName : Path.GetFileNameWithoutExtension(items[0].EntryName))
                + ".zip";
        }

        var parents = items.Select(item => ParentOf(item.Path)).Distinct(LibraryPaths.PathComparer).ToList();
        var parent = parents.Count == 1 ? parents[0] : string.Empty;
        return EntryName(parent.Length == 0 ? paths.RootName : parent[(parent.LastIndexOf('/') + 1)..]) + ".zip";
    }

    private static string ParentOf(string path) =>
        path.LastIndexOf('/') is var slash and >= 0 ? path[..slash] : string.Empty;

    private static bool IsInside(string path, string folder) =>
        folder.Length == 0
        || (
            path.Length > folder.Length
            && path[folder.Length] == '/'
            && path.StartsWith(folder, LibraryPaths.PathComparison)
        );

    internal static DateTimeOffset ZipTime(DateTime local) =>
        // A zip holds 1980 to 2107.
        local.Year < 1980
            ? new DateTime(1980, 1, 1, 0, 0, 0, DateTimeKind.Local)
        : local.Year > 2107 ? new DateTime(2107, 12, 31, 0, 0, 0, DateTimeKind.Local)
        : local;
}
