using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Search;

namespace Otools.Net.Sfe.Core.Files.FileChanges;

/// <summary>
/// Whether a new name can be used in a folder of the library: a name the system takes, not SFE's own, and short
/// enough for the index once the paths below it grow.
/// </summary>
public sealed class NewNameChecks(
    IDbContextFactory<SfeDbContext> dbFactory,
    LibraryPaths paths,
    IOptionsMonitor<SfeOptions> options
)
{
    private bool PortableNames => options.CurrentValue.Files.PortableNames;

    /// <summary>
    /// Why <paramref name="name"/> can't be a new name in the folder <paramref name="parent"/>; null when it can.
    /// </summary>
    internal (FileOperationResult? Error, string? Path) Check(string parent, string? name)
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

    /// <summary>
    /// Why the index could not hold the new paths of what is at <paramref name="full"/> once longer by
    /// <paramref name="growth"/> characters (SQL Server keeps paths to <see cref="SfeDbContext.MaxPathLength"/>); null
    /// when it can.
    /// </summary>
    internal async Task<string?> TooLongForTheIndexAsync(string full, int growth, CancellationToken cancellationToken)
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
}
