using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Files.Compression.Catalogs;

namespace Otools.Net.Sfe.Api.Endpoints.ArchiveFiles;

/// <summary>What <see cref="ExploreEndpoints.OpenEntryAsync"/> is asked to open, and what it answers.</summary>
public static partial class ExploreEndpoints
{
    /// <summary>The rights opening an entry needs at its archive, unless the route says otherwise.</summary>
    private static readonly string[] EntryRights = [Rights.ViewFiles, Rights.Download];

    /// <summary>
    /// An entry by its id (and its name, when given: it must be that), or by its path in the archive.
    /// </summary>
    private sealed record EntryKey(long? Id, string? Name, string? At);

    /// <summary>
    /// What <see cref="OpenEntryAsync"/> opens, and how: see there. <c>Rights</c> are those needed at the archive
    /// (<see cref="EntryRights"/> when null).
    /// </summary>
    private sealed record EntryOpening(
        string? Path,
        EntryKey Key,
        long? MaxSize,
        string? Unlock,
        bool Stored = false,
        string[]? Rights = null
    )
    {
        /// <summary>The rights checked at the archive.</summary>
        public string[] Needed => Rights ?? EntryRights;
    }

    /// <param name="Refused">Why it isn't opened (404, 403, a problem); else <paramref name="Data"/> is the entry's
    /// content, held to its declared size.</param>
    /// <param name="Data">The entry's content, held to its declared size; null when refused.</param>
    /// <param name="File">The entry; null when refused.</param>
    /// <param name="Full">The archive's full path.</param>
    /// <param name="Canonical">The archive's path in the library.</param>
    private sealed record OpenedEntry(
        Results<FileStreamHttpResult, NotFound, ForbidHttpResult, ProblemHttpResult>? Refused,
        Stream? Data,
        ArchiveFile? File,
        string Full,
        string Canonical
    );
}
