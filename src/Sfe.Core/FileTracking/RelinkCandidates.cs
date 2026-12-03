using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.FileTracking;

/// <summary>
/// The indexed files that may be where missing files went, for <see cref="RelinkService"/>.
/// </summary>
internal static class RelinkCandidates
{
    /// <summary>An indexed file that may be where a missing file went.</summary>
    /// <param name="Id">The indexed file's id.</param>
    /// <param name="FullName">Its full path.</param>
    /// <param name="Extension">Its extension; null when it has none.</param>
    /// <param name="Size">Its size, in bytes.</param>
    /// <param name="LastWriteTime">Its date.</param>
    /// <param name="RegisterTime">When it was indexed.</param>
    /// <param name="Sha1">Its fingerprint; null when not computed.</param>
    /// <param name="SameName">Same file name (and extension) as the missing file.</param>
    /// <param name="TagIds">Its tags.</param>
    internal sealed record Candidate(
        int Id,
        string FullName,
        string? Extension,
        long Size,
        DateTime LastWriteTime,
        DateTime RegisterTime,
        string? Sha1,
        bool SameName,
        List<int> TagIds
    );

    /// <summary>
    /// Indexed files of the library that may be each missing file: same size and fingerprint, or, when either has no
    /// fingerprint and <paramref name="matchByName"/> is set, same name, extension, size and modification time.
    /// </summary>
    public static async Task<ILookup<int, Candidate>> FindAsync(
        SfeDbContext db,
        LibraryPaths paths,
        IReadOnlyCollection<MissingFile> missing,
        bool matchByName,
        CancellationToken cancellationToken
    )
    {
        var sha1s = missing.Where(m => FileFingerprint.IsCurrent(m.Sha1)).Select(m => m.Sha1!).Distinct().ToList();
        var names = matchByName ? missing.Select(m => m.Name).Distinct().ToList() : [];
        if (sha1s.Count == 0 && names.Count == 0)
            return Array.Empty<Candidate>().ToLookup(_ => 0);

        var rows = await db
            .Files.AsNoTracking()
            .Where(f => (f.Sha1 != null && sha1s.Contains(f.Sha1)) || names.Contains(f.Name))
            .Select(f => new
            {
                f.Id,
                f.FullName,
                f.Name,
                f.Extension,
                f.Size,
                f.LastWriteTime,
                f.RegisterTime,
                f.Sha1,
                TagIds = f.TagLinks.Select(l => l.TagId).ToList(),
            })
            .ToListAsync(cancellationToken);
        rows = rows.Where(r => paths.ToRelative(r.FullName) is not null).ToList();

        return missing
            .SelectMany(m =>
                rows.Where(r =>
                        r.Size == m.Size
                        && (
                            FileFingerprint.IsCurrent(r.Sha1) && FileFingerprint.IsCurrent(m.Sha1)
                                ? string.Equals(r.Sha1, m.Sha1, StringComparison.OrdinalIgnoreCase)
                                : matchByName
                                    && SameName(r.Name, r.Extension, m)
                                    && SameTimestamp(r.LastWriteTime, m.LastWriteTime)
                        )
                    )
                    .Select(r =>
                        (
                            m.Id,
                            Candidate: new Candidate(
                                r.Id,
                                r.FullName,
                                r.Extension,
                                r.Size,
                                r.LastWriteTime,
                                r.RegisterTime,
                                r.Sha1,
                                SameName(r.Name, r.Extension, m),
                                r.TagIds
                            )
                        )
                    )
            )
            .ToLookup(x => x.Id, x => x.Candidate);
    }

    private static bool SameName(string name, string? extension, MissingFile missing) =>
        string.Equals(name, missing.Name, StringComparison.OrdinalIgnoreCase)
        && string.Equals(extension, missing.Extension, StringComparison.OrdinalIgnoreCase);

    // Copies to another file system can round the time (FAT keeps it to 2 seconds).
    private static bool SameTimestamp(DateTime a, DateTime b) => Math.Abs((a - b).TotalSeconds) <= 2;
}
