using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Search;

namespace Otools.Net.Sfe.Core.Files;

/// <summary>
/// The changes the web client makes to the library's files (agents/docs/development/file-management-plan.md): new
/// folders and renames for now. Paths are root-relative; the routes have checked the rights and folder rules of the
/// person (<see cref="FolderPolicy.AllowsThroughout"/> for a folder renamed). New names never replace anything: an
/// existing name, even one the person can't see, answers <see cref="FileOperationStatus.Exists"/>.
/// </summary>
public sealed partial class FileOperations(
    IDbContextFactory<SfeDbContext> dbFactory,
    LibraryPaths paths,
    LibraryBrowser browser,
    DirectoryIndexer indexer,
    ScanCoordinator scans,
    PathMoves moves,
    Trash trash,
    TenantBinding tenant,
    IOptionsMonitor<SfeOptions> options,
    ILogger<FileOperations> logger,
    FolderRuleService? rules = null
)
{
    /// <summary>
    /// Tries of a rename refused because a file is in use (a thumbnail being made...), and the wait between them.
    /// </summary>
    private const int InUseAttempts = 3;
    private static readonly TimeSpan InUseDelay = TimeSpan.FromMilliseconds(250);

    private bool PortableNames => options.CurrentValue.Files.PortableNames;

    /// <summary>
    /// Renames the file or folder <paramref name="path"/> to <paramref name="name"/>, in the same folder: what SFE
    /// keeps by path (index rows and tags, folder rules, settings, quick links, caches) follows it.
    /// </summary>
    public async Task<FileOperationResult> RenameAsync(
        string? path,
        string? name,
        FileActor actor,
        CancellationToken cancellationToken = default
    )
    {
        if (!TryFindExisting(path, out var existing))
            return FileOperationResult.Fail(FileOperationStatus.NotFound, "The file or folder was not found.");

        var parentPath = ParentOf(existing.Canonical);
        if (Target(parentPath, name) is { Error: { } error })
            return error;
        var rename = new Rename(
            existing,
            Path.Join(Path.GetDirectoryName(existing.Full)!, name),
            parentPath.Length == 0 ? name! : $"{parentPath}/{name}",
            name!
        );
        if (string.Equals(Path.GetFileName(existing.Full), name, StringComparison.Ordinal))
            return new FileOperationResult(FileOperationStatus.Done, Item(existing.Full, existing.IsFolder));

        if (!rename.CaseOnly && (File.Exists(rename.Target) || Directory.Exists(rename.Target)))
            return Exists(name!);
        var growth = rename.Target.Length - existing.Full.Length;
        if (await TooLongForTheIndexAsync(existing.Full, growth, cancellationToken) is { } tooLong)
            return FileOperationResult.Fail(FileOperationStatus.Invalid, tooLong);

        using var operation = scans.TryBeginOperation(existing.Full, rename.Target);
        if (operation is null)
            return ScanRunning();
        var (ruleMove, refused) = await BeginRuleMoveAsync(rename, actor, cancellationToken);
        if (refused is not null)
            return refused;
        await using (ruleMove)
        {
            if (await RenameOnDiskAsync(rename, ruleMove, actor, cancellationToken) is { } failed)
                return failed;
        }

        logger.LogInformation("{Account} renamed {Path} to {Name}", actor.Name, existing.Canonical, name);
        return new FileOperationResult(FileOperationStatus.Done, Item(rename.Target, existing.IsFolder));
    }

    /// <summary>
    /// Deletes the file or folder <paramref name="path"/>: to the trash, or for good with <paramref name="permanent"/>
    /// (the routes decide it from the request and <see cref="FileManagementOptions.DeletePermanently"/>). A link is
    /// deleted as a link.
    /// </summary>
    public async Task<FileOperationResult> DeleteAsync(
        string? path,
        bool permanent,
        FileActor actor,
        CancellationToken cancellationToken = default
    )
    {
        if (!TryFindExisting(path, out var existing))
            return FileOperationResult.Fail(FileOperationStatus.NotFound, "The file or folder was not found.");
        var (full, canonical, isFolder) = existing;

        using var operation = scans.TryBeginOperation(full);
        if (operation is null)
            return ScanRunning();
        var name = Path.GetFileName(full);
        try
        {
            if (permanent)
            {
                await trash.DeleteForGoodAsync(full, canonical, isFolder, actor, cancellationToken);
                return new FileOperationResult(FileOperationStatus.Done);
            }
            return new FileOperationResult(
                FileOperationStatus.Done,
                TrashId: await trash.MoveInAsync(full, canonical, isFolder, actor, cancellationToken)
            );
        }
        catch (LinksInsideException)
        {
            return FileOperationResult.Fail(
                FileOperationStatus.TrashUnavailable,
                $"“{name}” can't go to the trash: it is on another drive and holds links. "
                    + $"Delete it permanently instead?"
            );
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "{Account} could not delete {Path}", actor.Name, canonical);
            return DiskFailure(ex, $"“{name}” could not be deleted");
        }
    }

    /// <summary>
    /// Why <paramref name="name"/> can't be a new name in the folder <paramref name="parent"/>; null when it can.
    /// </summary>
    private (FileOperationResult? Error, string? Path) Target(string parent, string? name)
    {
        if (FileNames.Check(name, PortableNames) is { } message)
            return (FileOperationResult.Fail(FileOperationStatus.Invalid, message), null);
        var path = parent.Length == 0 ? name! : $"{parent}/{name}";
        // SFE's work folder at the root, or a name the system would read as another one.
        if (!paths.TryResolve(path, out var full) || !LibraryPaths.PathComparer.Equals(Path.GetFileName(full), name))
        {
            return (
                FileOperationResult.Fail(
                    FileOperationStatus.Invalid,
                    $"“{name}” is reserved for SFE's own files: pick another name."
                ),
                null
            );
        }

        return (null, path);
    }

    private static async Task MoveOnDiskAsync(
        string from,
        string to,
        bool isFolder,
        bool caseOnly,
        CancellationToken cancellationToken
    )
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                if (caseOnly)
                {
                    // Some systems take a move to the same path (other case) as nothing to do: go through another name.
                    var temporary = Path.Join(Path.GetDirectoryName(from)!, $".sfe-rename-{Guid.NewGuid():N}");
                    Move(from, temporary);
                    try
                    {
                        Move(temporary, to);
                    }
                    catch
                    {
                        Move(temporary, from);
                        throw;
                    }
                }
                else
                {
                    Move(from, to);
                }
                return;
            }
            catch (IOException ex) when (attempt < InUseAttempts && IsInUse(ex))
            {
                // A thumbnail or a fingerprint being made holds the file for a moment.
                await Task.Delay(InUseDelay, cancellationToken);
            }
        }

        void Move(string source, string destination)
        {
            if (isFolder)
                Directory.Move(source, destination);
            else
                File.Move(source, destination, overwrite: false);
        }
    }

    /// <summary>
    /// Why the index could not hold the new paths of what is at <paramref name="full"/> once longer by
    /// <paramref name="growth"/> characters (SQL Server keeps paths to <see cref="SfeDbContext.MaxPathLength"/>); null
    /// when it can.
    /// </summary>
    private async Task<string?> TooLongForTheIndexAsync(string full, int growth, CancellationToken cancellationToken)
    {
        if (growth <= 0)
            return null;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        if (db.PathLengthLimit is not { } limit)
            return null;
        var longest = Math.Max(
            await db
                .Files.Where(SearchPredicateBuilder.InTree<FileEntry>(db, f => f.FullName, full))
                .MaxAsync(f => (int?)f.FullName.Length, cancellationToken)
                ?? 0,
            await db
                .Directories.Where(SearchPredicateBuilder.InTree<DirectoryEntry>(db, d => d.FullName, full))
                .MaxAsync(d => (int?)d.FullName.Length, cancellationToken)
                ?? 0
        );
        return longest > 0 && longest + growth > limit
            ? $"The new name is too long: the full paths of some files would pass the {limit} characters the index can "
                + $"keep. Pick a shorter name."
            : null;
    }

    private LibraryItem Item(string full, bool isFolder) =>
        browser.ToItem(isFolder ? new DirectoryInfo(full) : new FileInfo(full))!;

    private static FileOperationResult Exists(string name) =>
        FileOperationResult.Fail(FileOperationStatus.Exists, $"There is already a file or folder named “{name}” here.");

    private static FileOperationResult ScanRunning() =>
        FileOperationResult.Fail(
            FileOperationStatus.ScanRunning,
            "A scan is running over this folder: try again when it has finished."
        );

    /// <summary>The disk refused: said without the server's paths (the exception's message has them).</summary>
    internal static FileOperationResult DiskFailure(Exception ex, string what) =>
        FileOperationResult.Fail(
            FileOperationStatus.Failed,
            ex switch
            {
                UnauthorizedAccessException refused => $"{what}: {DiskRefusals.Reason(refused)}",
                IOException io when IsInUse(io) =>
                    $"{what}: it is in use, by another program or a video playing. Close it and try again.",
                // Windows answers "access denied" when a folder holds an open file, as when the account may not write.
                IOException { HResult: AccessDenied } =>
                    $"{what}: a file in it is in use (another program, a video playing), "
                        + $"or the server's account may not change files there.",
                _ => $"{what}: the disk refused it.",
            }
        );

    private const int AccessDenied = unchecked((int)0x80070005);

    /// <summary>A sharing or lock violation (Windows): another program has the file open.</summary>
    private static bool IsInUse(IOException ex) => (ex.HResult & 0xFFFF) is 32 or 33;

    private string Display(string relative) => relative.Length == 0 ? paths.RootName : relative;

    private static string ParentOf(string path) =>
        path.LastIndexOf('/') is var slash and >= 0 ? path[..slash] : string.Empty;

    /// <summary>The file or folder at <paramref name="path"/>, there now; never the root.</summary>
    private bool TryFindExisting(string? path, [NotNullWhen(true)] out ExistingItem? existing)
    {
        existing = null;
        if (
            LibraryPaths.NormalizeRelative(path) is not { Length: > 0 } relative
            || !paths.TryResolve(relative, out var full)
            || paths.ToRelative(full) is not { Length: > 0 } canonical
        )
        {
            return false;
        }

        var isFolder = Directory.Exists(full);
        if (!isFolder && !File.Exists(full))
            return false;
        existing = new ExistingItem(full, canonical, isFolder);
        return true;
    }

    /// <summary>The folder rules of a folder renamed, ready to follow it; why they can't.</summary>
    private async Task<(FolderRuleMove? Move, FileOperationResult? Refused)> BeginRuleMoveAsync(
        Rename rename,
        FileActor actor,
        CancellationToken cancellationToken
    )
    {
        if (!rename.From.IsFolder || rules is null || tenant.TenantId is not { } tenantId)
            return (null, null);
        var begun = await rules.BeginMoveAsync(
            tenantId,
            rename.From.Canonical,
            rename.TargetPath,
            keepAccess: false,
            actor.AccountId,
            cancellationToken
        );
        if (begun.Status == AccessStatus.Ok)
            return (begun.Value, null);
        return (
            null,
            FileOperationResult.Fail(
                FileOperationStatus.Conflict,
                begun.Problem is not null
                    ? $"“{rename.Name}” can't be used here: folder rules are set for a folder of that name. "
                        + $"An administrator can remove them or point them elsewhere (Folder access)."
                    : begun.Errors?.Values.SelectMany(e => e).FirstOrDefault()
                        ?? "The folder's rules can't follow it there."
            )
        );
    }

    /// <summary>
    /// The rename on the disk, then what SFE keeps by path moved after it: why not (the rules' move undone), or null.
    /// </summary>
    private async Task<FileOperationResult?> RenameOnDiskAsync(
        Rename rename,
        FolderRuleMove? ruleMove,
        FileActor actor,
        CancellationToken cancellationToken
    )
    {
        var (from, target, _, name) = rename;
        try
        {
            await MoveOnDiskAsync(from.Full, target, from.IsFolder, rename.CaseOnly, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (ruleMove is not null)
                await ruleMove.AbortAsync(CancellationToken.None);
            logger.LogWarning(ex, "{Account} could not rename {Path} to {Name}", actor.Name, from.Canonical, name);
            return File.Exists(target) || (!rename.CaseOnly && Directory.Exists(target))
                ? Exists(name)
                : DiskFailure(ex, $"“{Path.GetFileName(from.Full)}” could not be renamed");
        }

        // The disk has changed: what follows can't undo it, so it no longer stops when the person leaves.
        await moves.MoveAsync(from.Full, target, from.IsFolder, CancellationToken.None);
        if (ruleMove is not null)
            await ruleMove.CompleteAsync(CancellationToken.None);
        return null;
    }

    /// <summary>A file or folder of the library: its full path, its path in the library, whether a folder.</summary>
    private sealed record ExistingItem(string Full, string Canonical, bool IsFolder);

    /// <summary>A rename: what is renamed, its new full and relative paths and its new name.</summary>
    private sealed record Rename(ExistingItem From, string Target, string TargetPath, string Name)
    {
        /// <summary>On Windows "photo.jpg" → "Photo.jpg" is one file: allowed (through a temporary name).</summary>
        public bool CaseOnly => LibraryPaths.PathComparer.Equals(From.Full, Target);
    }
}
