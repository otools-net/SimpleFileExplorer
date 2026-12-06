using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Connections.Previews;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Options.Browsing;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Tagging;

namespace Otools.Net.Sfe.Core.Indexing;

/// <summary>
/// Mirrors a folder tree into the file index.
/// Folders are processed breadth-first, a bounded number at a time, each with its own DbContext.
/// </summary>
public sealed partial class DirectoryIndexer(
    IDbContextFactory<SfeDbContext> dbFactory,
    LibraryBrowser browser,
    MediaClassifier classifier,
    MediaDimensions dimensions,
    LibraryPaths paths,
    IOptionsMonitor<SfeOptions> options,
    FolderDefaultTags defaultTags,
    ILogger<DirectoryIndexer> logger
)
{
    // Settings can change between (and during) scans: read them when used. The name sets are rebuilt only when the
    // lists change (a new options instance comes with new lists).
    private NameCache? _ignoredDirectories;
    private NameCache? _ignoredFiles;
    private NameCache? _excludedFolders;

    private ScanOptions Scan => options.CurrentValue.Scan;

    /// <summary>File rows written (or deleted) per database round trip.</summary>
    private const int SaveBatchSize = 1000;

    /// <summary>A folder to visit.</summary>
    /// <param name="Path">Its full path, as reached (through links).</param>
    /// <param name="RealPath">Physical location once symbolic links/junctions on the way are resolved.</param>
    /// <param name="LinkParents">
    /// Real paths of the folders where a link was followed on the way here. With <paramref name="RealPath"/>,
    /// every real folder above this one on the branch is one of these or one of their ancestors.
    /// </param>
    private sealed record PendingDirectory(string Path, string RealPath, string[] LinkParents);

    /// <summary>
    /// Brings the index of <paramref name="fullPath"/> in line with the disk: its files, and its sub-folders level
    /// by level when <paramref name="recursive"/>. A folder excluded from scans is left as it is.
    /// </summary>
    /// <param name="fullPath">The folder.</param>
    /// <param name="recursive">Also index every folder below it.</param>
    /// <param name="progress">Counts what is done, as the scan's status shows it.</param>
    /// <param name="cancellationToken">Stops the indexing.</param>
    public async Task IndexAsync(
        string fullPath,
        bool recursive,
        ScanProgress progress,
        CancellationToken cancellationToken = default
    )
    {
        // "D:\Media\" and "D:\Media" are the same folder: store it the way enumeration reports it (no trailing
        // separator), otherwise its sub-folders cannot find their parent. Drive roots keep theirs.
        var start = Path.TrimEndingDirectorySeparator(Path.GetFullPath(fullPath));
        // A folder excluded from scans (or inside one) keeps what is indexed there as it is.
        if (FolderExclusions.Of(options.CurrentValue).IsExcluded(ExclusionKind.Scan, paths, start))
            return;
        var level = new List<PendingDirectory> { new(start, start, []) };
        var parallel = new ParallelOptions
        {
            MaxDegreeOfParallelism = Math.Max(1, Scan.Parallelism),
            CancellationToken = cancellationToken,
        };
        progress.AddQueued(level.Count);

        while (level.Count > 0)
        {
            var next = new List<PendingDirectory>();
            await Parallel.ForEachAsync(level, parallel, (directory, ct) =>
                TryVisitAsync(directory, recursive ? next : null, progress, ct)
            );

            level = next;
        }

        progress.CurrentDirectory = null;
    }

    /// <summary>
    /// Indexes one folder of a level, adding its sub-folders to <paramref name="next"/> (none when null); a failure is
    /// counted and logged, the scan goes on.
    /// </summary>
    private async ValueTask TryVisitAsync(
        PendingDirectory directory,
        List<PendingDirectory>? next,
        ScanProgress progress,
        CancellationToken cancellationToken
    )
    {
        progress.CurrentDirectory = directory.Path;
        try
        {
            var children = await IndexDirectoryAsync(directory, progress, cancellationToken);
            if (next is not null)
            {
                lock (next)
                    next.AddRange(children);
                progress.AddQueued(children.Count);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            progress.AddError();
            logger.LogWarning(ex, "Failed to index {Directory}", directory.Path);
        }

        progress.AddQueued(-1);
        progress.AddDirectory();
    }

    /// <summary>Synchronizes one folder and its files; returns the sub-folders to visit.</summary>
    private async Task<IReadOnlyList<PendingDirectory>> IndexDirectoryAsync(
        PendingDirectory pending,
        ScanProgress progress,
        CancellationToken cancellationToken
    )
    {
        var directoryInfo = new DirectoryInfo(pending.Path);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var maxPathLength = db.PathLengthLimit;

        if (!directoryInfo.Exists)
        {
            progress.AddRemoved(await DeleteTreeAsync(db, pending.Path, cancellationToken));
            progress.AddDroppedFolder(pending.Path);
            return [];
        }

        if (IsIgnoredDirectory(directoryInfo))
            return [];

        var directory = await FindOrCreateDirectoryAsync(db, directoryInfo, cancellationToken);
        // Saved first: its id is needed by the file batches, which are saved (and untracked) as they fill up.
        await db.SaveChangesAsync(cancellationToken);

        var defaults = await defaultTags.ForFolderAsync(directoryInfo.FullName, cancellationToken);
        var files = new FolderFiles(db, directory.Id, directoryInfo, defaults, maxPathLength, progress);
        await SynchronizeFilesAsync(files, cancellationToken);

        var subDirectories = new List<PendingDirectory>();
        // Folders excluded from scans: not visited, and what the index has of them stays.
        var kept = new List<string>();
        foreach (var child in directoryInfo.EnumerateDirectories("*", browser.EnumerationOptions))
        {
            if (IsExcludedFolder(child))
            {
                kept.Add(Path.TrimEndingDirectorySeparator(child.FullName));
                continue;
            }
            if (IsIgnoredDirectory(child) || !IsStorable(child.FullName, maxPathLength))
                continue;
            if (ToPending(pending, child) is { } next)
                subDirectories.Add(next);
        }

        var onDisk = subDirectories.Select(d => d.Path).Concat(kept).ToHashSet(LibraryPaths.PathComparer);
        var obsolete = await db
            .Directories.Where(d => d.ParentId == directory.Id)
            .Select(d => d.FullName)
            .ToListAsync(cancellationToken);
        foreach (var removed in obsolete.Where(d => !onDisk.Contains(d)))
        {
            progress.AddRemoved(await DeleteTreeAsync(db, removed, cancellationToken));
            progress.AddDroppedFolder(removed);
        }

        return subDirectories;
    }

    /// <summary>
    /// Describes a sub-folder to visit, or returns null when it is a symbolic link (or junction) leading back to a
    /// folder already being indexed on this branch, which would otherwise be followed forever.
    /// </summary>
    private PendingDirectory? ToPending(PendingDirectory parent, DirectoryInfo child)
    {
        if (child.LinkTarget is null)
            return new PendingDirectory(child.FullName, Path.Join(parent.RealPath, child.Name), parent.LinkParents);

        string target;
        try
        {
            target = Path.TrimEndingDirectorySeparator(
                child.ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? child.FullName
            );
        }
        catch (IOException ex)
        {
            logger.LogWarning(ex, "Skipping {Directory}: cannot resolve its link target", child.FullName);
            return null;
        }

        if (IsSameOrAncestor(target, parent.RealPath) || parent.LinkParents.Any(p => IsSameOrAncestor(target, p)))
        {
            logger.LogInformation(
                "Skipping {Directory}: it links back to {Target}, which is already being indexed",
                child.FullName,
                target
            );
            return null;
        }

        return new PendingDirectory(child.FullName, target, [.. parent.LinkParents, parent.RealPath]);
    }

    private static bool IsSameOrAncestor(string candidate, string path) =>
        string.Equals(candidate, path, LibraryPaths.PathComparison)
        || path.StartsWith(
            Path.EndsInDirectorySeparator(candidate) ? candidate : candidate + Path.DirectorySeparatorChar,
            LibraryPaths.PathComparison
        );

    private static async Task<DirectoryEntry> FindOrCreateDirectoryAsync(
        SfeDbContext db,
        DirectoryInfo info,
        CancellationToken cancellationToken
    )
    {
        var fullName = info.FullName;
        var entity = await db.Directories.FirstOrDefaultAsync(d => d.FullName == fullName, cancellationToken);
        if (entity is null)
        {
            entity = new DirectoryEntry { FullName = fullName, Name = info.Name };
            db.Directories.Add(entity);
        }

        entity.CreationTime = info.CreationTime;
        entity.LastAccessTime = info.LastAccessTime;
        entity.LastWriteTime = info.LastWriteTime;

        if (entity.ParentId is null && info.Parent is not null)
        {
            entity.ParentId = await db
                .Directories.Where(d => d.FullName == info.Parent.FullName)
                .Select(d => (int?)d.Id)
                .FirstOrDefaultAsync(cancellationToken);
        }

        return entity;
    }

    /// <summary>
    /// A file entering the index: with the default tags of its folder (<see cref="FolderDefaultTags"/>).
    /// </summary>
    private static FileEntry NewEntry(string fullName, int directoryId, int[] defaults) =>
        new()
        {
            FullName = fullName,
            DirectoryId = directoryId,
            TagLinks = [.. defaults.Select(tagId => new FileTag { TagId = tagId })],
        };

    /// <summary>
    /// Tagged files no longer found are kept for relinking (<see cref="FileTracking.RelinkService"/>).
    /// </summary>
    private bool RememberMissing => options.CurrentValue.FileTracking.Relink.Enabled;

    /// <summary>
    /// The resolution and duration of this file are wanted and can be read now (videos and audio need ffmpeg).
    /// </summary>
    private bool ReadsResolution(FileInfo file) =>
        Scan.ReadResolution && dimensions.CanRead(classifier.Classify(file.Extension));

    /// <summary>
    /// The index has not read what it keeps of this file yet: the resolution of an image, the resolution and duration
    /// of a video, the duration of an audio file. Videos and audio indexed by a version that did not read durations
    /// get theirs from the next scan.
    /// </summary>
    private bool LacksMediaProperties(FileInfo file, int? width, double? duration) =>
        classifier.Classify(file.Extension) switch
        {
            ItemKind.Video => width is null || duration is null,
            ItemKind.Audio => duration is null,
            _ => width is null,
        };

    /// <summary>
    /// Copies the file's properties to its index entry, and its fingerprint and resolution when asked to.
    /// </summary>
    private async Task CopyAsync(
        FileInfo file,
        FileEntry entry,
        bool fingerprint,
        bool resolution,
        CancellationToken cancellationToken
    )
    {
        entry.Name = Path.GetFileNameWithoutExtension(file.Name);
        entry.Extension = file.Extension;
        entry.Size = file.Length;
        entry.CreationTime = file.CreationTime;
        entry.LastAccessTime = file.LastAccessTime;
        entry.LastWriteTime = file.LastWriteTime;
        // The first bytes, as the fingerprint reads them: the health check looks at them.
        byte[]? start = null;
        if (fingerprint)
        {
            start = new byte[MediaSniffer.StartLength];
            entry.Sha1 = await TryFingerprintAsync(file.FullName, start, cancellationToken);
        }
        entry.HealthFlags = await CheckHealthAsync(file, entry.Sha1 is null ? null : start, cancellationToken);
        if (
            resolution
            && await dimensions.ReadAsync(file.FullName, classifier.Classify(file.Extension), cancellationToken)
                is { } media
        )
        {
            entry.Width = media.Size?.Width;
            entry.Height = media.Size?.Height;
            entry.Duration = media.Duration;
        }
    }

    private async Task<string?> TryFingerprintAsync(string file, byte[] start, CancellationToken cancellationToken)
    {
        try
        {
            return await FileFingerprint.ComputeAsync(file, start, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Cannot fingerprint {File}", file);
            return null;
        }
    }

    private bool IsIgnoredDirectory(DirectoryInfo directory) =>
        NameSet(ref _ignoredDirectories, Scan.IgnoredDirectories).Contains(directory.Name)
        || IsExcludedFolder(directory)
        || LibraryPaths.IsPartial(directory.Name) // being written: indexed once it has its name
        // SFE's work folder (the trash...) is never indexed.
        || (
            directory.Name.Length == LibraryPaths.WorkFolderName.Length
            && paths.ToRelative(directory.FullName) is { } relative
            && LibraryPaths.IsWorkFolderRelative(relative)
        );

    /// <summary>The folder itself is on <see cref="ScanOptions.ExcludedFolders"/>.</summary>
    private bool IsExcludedFolder(DirectoryInfo directory) =>
        ExcludedSet().Contains(Path.TrimEndingDirectorySeparator(directory.FullName));

    /// <summary>Full paths of <see cref="ScanOptions.ExcludedFolders"/>, without trailing separator.</summary>
    private HashSet<string> ExcludedSet()
    {
        var folders = Scan.ExcludedFolders;
        if (_excludedFolders is { } cached && ReferenceEquals(cached.Source, folders))
            return cached.Names;
        var set = new HashSet<string>(
            folders
                .Select(f => paths.TryResolve(f, out var full) ? Path.TrimEndingDirectorySeparator(full) : null)
                .OfType<string>(),
            LibraryPaths.PathComparer
        );
        _excludedFolders = new NameCache(folders, set);
        return set;
    }

    private bool IsIgnoredFile(FileInfo file) =>
        NameSet(ref _ignoredFiles, Scan.IgnoredFiles).Contains(file.Name) || LibraryPaths.IsPartial(file.Name);

    /// <summary>A class, so that parallel scan tasks swap it with one atomic reference write.</summary>
    private sealed record NameCache(List<string> Source, HashSet<string> Names);

    private static HashSet<string> NameSet(ref NameCache? cache, List<string> names)
    {
        if (cache is { } cached && ReferenceEquals(cached.Source, names))
            return cached.Names;
        var set = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
        cache = new NameCache(names, set);
        return set;
    }

    private static bool IsStorable(string fullName, int? maxPathLength) =>
        maxPathLength is null || fullName.Length <= maxPathLength;

    // SQL Server DATETIME has a ~3 ms resolution: a sub-second difference is a rounding artifact, not a change.
    private static bool SameTimestamp(DateTime stored, DateTime actual) => Math.Abs((stored - actual).TotalSeconds) < 1;
}
