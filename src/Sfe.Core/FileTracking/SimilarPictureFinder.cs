using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Indexing.PictureHashes;
using Otools.Net.Sfe.Core.Tasks;
using static Otools.Net.Sfe.Core.FileTracking.SimilarGroups;

namespace Otools.Net.Sfe.Core.FileTracking;

/// <summary>
/// Pictures that look alike but have other bytes: copies at another size, quality or format, or slightly cropped,
/// that <see cref="DuplicateFinder"/> can't see. Compares the hashes of the indexed pictures
/// (<see cref="PictureHash"/>, made by the "Hash pictures" task) with <see cref="PictureMatcher"/>, groups formed as
/// the similar videos' are (<see cref="SimilarComparison"/>).
/// </summary>
/// <remarks>
/// Memory: the hashes are read from their index alone (<c>IX_Files_PictureHash_Id</c>, an id and 8 bytes each, at
/// most <see cref="MaxPictures"/>); only the pictures that end in a group are then read with their paths.
/// </remarks>
public sealed partial class SimilarPictureFinder(
    SimilarComparisonServices services,
    PictureHashBackfill hashes,
    ILogger<SimilarPictureFinder> logger
) : SimilarComparison(services, BackgroundTaskKind.SimilarPictures, "pictures", logger)
{
    /// <summary>
    /// Hashes 10 bits apart (84 %): beyond, different pictures of one scene start to look alike, and the comparison
    /// would have to look at many more buckets (<see cref="PictureMatcher"/>).
    /// </summary>
    public const int LowestMinimumPercent = 84;

    /// <summary>
    /// Pictures compared at most (about 160 MB while comparing); the others are left out, and logged.
    /// </summary>
    internal const int MaxPictures = 1 << 23;

    /// <summary>Rows read at a time for the pictures of the groups.</summary>
    private const int RowBatch = 1000;

    private const int CountEvery = 4096;

    private int _waiting;

    /// <summary>Compares the hashed pictures and keeps their groups for the pages.</summary>
    /// <returns>The summary of the run.</returns>
    private protected override async Task<string> CompareAsync(int run, CancellationToken cancellationToken)
    {
        var settings = Services.Options.CurrentValue.FileTracking.SimilarPictures;
        var minimumPercent = Math.Clamp(settings.MinimumPercent, LowestMinimumPercent, 100);
        var (ids, values) = await ReadHashesAsync(cancellationToken);
        var found = PictureMatcher.FindGroups(values, PictureHash.MaxDistance(minimumPercent), cancellationToken);
        var groups = await ToStoredAsync(found, ids, values, cancellationToken);
        groups.Sort(MostWastedFirst);
        Volatile.Write(ref _waiting, await hashes.CountDueAsync(cancellationToken));
        PublishMembers(groups);
        Publish(new Snapshot(run, groups, ids.Length, ids.Length, minimumPercent));
        Logger.LogInformation(
            "Comparison of the pictures finished: {Compared} pictures compared, {Groups} groups of similar pictures",
            ids.Length,
            groups.Count
        );
        return $"{ids.Length:N0} pictures compared, {groups.Count:N0} groups of similar pictures";
    }

    /// <summary>The id and hash of every hashed picture, from the hashes' index alone.</summary>
    private async Task<(int[] Ids, long[] Values)> ReadHashesAsync(CancellationToken cancellationToken)
    {
        await using var db = await Services.DbFactory.CreateDbContextAsync(cancellationToken);
        var hashed = db.Files.AsNoTracking().Where(f => f.PictureHash != null);
        var total = await hashed.CountAsync(cancellationToken);
        SetTotal(Math.Min(total, MaxPictures));
        if (total > MaxPictures)
            Logger.LogWarning("{Total} pictures are hashed: only the first {Max} are compared", total, MaxPictures);

        var ids = new List<int>(Math.Min(total, MaxPictures));
        var values = new List<long>(ids.Capacity);
        var rows = hashed
            .OrderBy(f => f.PictureHash)
            .ThenBy(f => f.Id)
            .Select(f => new { f.Id, Hash = f.PictureHash!.Value })
            .AsAsyncEnumerable();
        await foreach (var row in rows.WithCancellation(cancellationToken))
        {
            if (ids.Count == MaxPictures)
                break;
            ids.Add(row.Id);
            values.Add(row.Hash);
            if (ids.Count % CountEvery == 0)
                CountChecked(CountEvery);
        }

        CountChecked(ids.Count % CountEvery);
        return ([.. ids], [.. values]);
    }

    /// <summary>A picture of a group as the index has it.</summary>
    private sealed record PictureRow(int Id, string FullName, long Size, int? Width, int? Height);

    /// <summary>
    /// The groups with their pictures' paths and sizes; pictures no longer indexed, or of another root, are left out,
    /// and groups with fewer than two left.
    /// </summary>
    private async Task<List<StoredGroup>> ToStoredAsync(
        List<List<int>> found,
        int[] ids,
        long[] values,
        CancellationToken cancellationToken
    )
    {
        var rows = await ReadRowsAsync([.. found.SelectMany(g => g).Select(i => ids[i])], cancellationToken);
        var groups = new List<StoredGroup>(found.Count);
        foreach (var group in found)
        {
            List<(PictureRow Row, long Hash)> members =
            [
                .. group.Where(i => rows.ContainsKey(ids[i])).Select(i => (rows[ids[i]], values[i])),
            ];
            if (members.Count > 1)
                groups.Add(ToStored(members));
        }

        return groups;
    }

    private async Task<Dictionary<int, PictureRow>> ReadRowsAsync(List<int> ids, CancellationToken cancellationToken)
    {
        var rows = new Dictionary<int, PictureRow>(ids.Count);
        await using var db = await Services.DbFactory.CreateDbContextAsync(cancellationToken);
        foreach (var batch in ids.Chunk(RowBatch))
        {
            var read = await db
                .Files.AsNoTracking()
                .Where(f => batch.Contains(f.Id))
                .Select(f => new PictureRow(f.Id, f.FullName, f.Size, f.Width, f.Height))
                .ToListAsync(cancellationToken);
            foreach (var row in read.Where(r => Services.Paths.ToRelative(r.FullName) is not null))
                rows[row.Id] = row;
        }

        return rows;
    }

    /// <summary>
    /// The group with its reference first: the most pixels (likely the original), then the biggest file; the others
    /// by how alike they are to it.
    /// </summary>
    private static StoredGroup ToStored(List<(PictureRow Row, long Hash)> members)
    {
        var reference = members
            .OrderByDescending(m => (long)(m.Row.Width ?? 0) * (m.Row.Height ?? 0))
            .ThenByDescending(m => m.Row.Size)
            .ThenBy(m => m.Row.FullName, StringComparer.Ordinal)
            .First();
        var others = members
            .Where(m => m.Row.Id != reference.Row.Id)
            .Select(m => new StoredMember(
                m.Row.Id,
                m.Row.FullName,
                m.Row.Size,
                PictureHash.Similarity(PictureHash.Distance(reference.Hash, m.Hash)),
                0
            ))
            .OrderByDescending(m => m.Match)
            .ThenBy(m => m.FullName, StringComparer.Ordinal);
        var first = new StoredMember(reference.Row.Id, reference.Row.FullName, reference.Row.Size, null, 0);
        return Of([first, .. others]);
    }
}
