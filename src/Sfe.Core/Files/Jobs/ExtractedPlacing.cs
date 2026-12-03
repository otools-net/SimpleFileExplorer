using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Files.Compression;
using Otools.Net.Sfe.Core.Files.DiskAccess;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.Jobs;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Files;

/// <summary>
/// What an extraction (<see cref="JobExtractions"/>) took out of its archive, given its place in the target: into a
/// new folder, or item by item with the clash questions; then indexed.
/// </summary>
public sealed class ExtractedPlacing(
    LibraryPaths paths,
    LibraryClashes clashes,
    ScanCoordinator scans,
    PartialItems partials,
    DirectoryIndexer indexer,
    LibraryBrowser browser,
    ILogger<FileJobs> logger
)
{
    /// <summary>
    /// Places what came out into the target: into a new folder (named after the archive, or after its one top folder),
    /// or item by item (clashes asked, folders merged). The partial folder goes in any case. The new path is null when
    /// nothing came out; a scan running where it goes is the job's answer.
    /// </summary>
    internal async Task<(string? NewPath, int Skipped, FileJobItem? ScanRunning)> PlaceAsync(
        ExtractionRun run,
        List<(string Full, bool IsFolder)> placed,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var top = Directory.EnumerateFileSystemEntries(run.Partial).Take(2).ToList();
            if (top.Count == 0)
                return (null, 0, null);
            if (!run.Job.Request.NewFolder || run.Archive.Format == ArchiveFormat.Single)
            {
                var from = new MergedFolder(run.Partial, "", run.TargetFull, run.TargetPath);
                return (
                    run.TargetPath,
                    await PlaceItemsAsync(run.Job, run.Path, from, placed, cancellationToken),
                    null
                );
            }

            // One folder at the top keeps its name ("trip.zip" holding "trip/" gives "trip", not "trip/trip").
            var single = top.Count == 1 && Directory.Exists(top[0]) ? top[0] : null;
            var folderName = single is null ? run.Stem : Path.GetFileName(single);
            var taken = (string n) => LibraryClashes.Taken(run.TargetFull)(n) || clashes.Reserved(run.TargetPath, n);
            if (taken(folderName))
                folderName = FileNames.KeepBoth(folderName, true, taken) ?? throw new IOException("No free name.");
            var destination = Path.Combine(run.TargetFull, folderName);
            using var place = scans.TryBeginOperation(destination);
            if (place is null)
            {
                partials.RemoveFolder(run.Partial);
                return (null, 0, LibraryClashes.ScanRunning(run.Path));
            }
            Directory.Move(single ?? run.Partial, destination);
            placed.Add((destination, true));
            return (LibraryClashes.Join(run.TargetPath, folderName), 0, null);
        }
        finally
        {
            partials.RemoveFolder(run.Partial);
        }
    }

    /// <summary>
    /// What was extracted into <c>from.Source</c> (the partial folder, or a folder of it) given its place in
    /// <c>from.Into</c>: each name taken asked (a folder may be merged, its items placed in turn). The result is how
    /// many were left out.
    /// </summary>
    private async Task<int> PlaceItemsAsync(
        JobRun job,
        string path,
        MergedFolder from,
        List<(string Full, bool IsFolder)> placed,
        CancellationToken cancellationToken
    )
    {
        var skipped = 0;
        foreach (var item in Directory.EnumerateFileSystemEntries(from.Source).ToList())
        {
            var isFolder = Directory.Exists(item);
            var (itemName, refused, merge) = await clashes.ClashAsync(
                job,
                new ClashCheck
                {
                    Path = path,
                    Source = item,
                    IsFolder = isFolder,
                    TargetPath = from.IntoPath,
                    TargetFull = from.Into,
                    Name = Path.GetFileName(item),
                    MergeRight = Rights.ExtractFiles,
                },
                cancellationToken
            );
            var destination = refused is null ? Path.Combine(from.Into, itemName!) : null;
            if (destination is not null && merge)
            {
                var into = new MergedFolder(item, "", destination, LibraryClashes.Join(from.IntoPath, itemName!));
                skipped += await PlaceItemsAsync(job, path, into, placed, cancellationToken);
                continue;
            }
            using var place = destination is null ? null : scans.TryBeginOperation(destination);
            if (place is null)
            {
                skipped++;
                continue;
            }
            FileTree.Move(item, destination!, isFolder);
            placed.Add((destination!, isFolder));
        }
        return skipped;
    }

    /// <summary>
    /// Indexes the files placed now and asks a scan of the folders placed (of the one folder, or of the target holding
    /// several: one scan runs at a time); a failure leaves them to the next scan.
    /// </summary>
    internal async Task IndexAsync(ExtractionRun run, List<(string Full, bool IsFolder)> placed)
    {
        try
        {
            browser.Invalidate(run.TargetFull);
            var files = placed.Where(p => !p.IsFolder).Select(p => p.Full).ToList();
            if (files.Count > 0)
                await indexer.IndexFilesAsync(files, CancellationToken.None);
            var folders = placed.Where(p => p.IsFolder).Select(p => paths.ToRelative(p.Full)!).ToList();
            if (folders.Count == 1)
                run.Job.CopiedFolders.Add(folders[0]);
            else if (folders.Count > 1)
                run.Job.CopiedFolders.Add(run.TargetPath);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(
                ex,
                "What was extracted from {Path} could not be indexed: the next scan does",
                run.Archive.SourcePath
            );
        }
    }
}
