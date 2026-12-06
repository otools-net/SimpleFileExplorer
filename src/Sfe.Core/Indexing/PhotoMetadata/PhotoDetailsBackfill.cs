using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Indexing.PhotoMetadata;

/// <summary>
/// The index's work of the "Read photo details" task (<see cref="PhotoDetailsTask"/>): which pictures and videos still
/// lack the details of the current reader, read a batch at a time through <c>IX_Files_Extension_DetailsVersion_Id</c>
/// (one extension, one version, by id), never the whole index at once.
/// </summary>
public sealed class PhotoDetailsBackfill(
    IDbContextFactory<SfeDbContext> dbFactory,
    MediaClassifier classifier,
    LibraryPaths paths,
    PhotoDetailsReader reader
)
{
    /// <summary>
    /// Files read, then written, at a time: a short write, so that scans and tagging go on meanwhile.
    /// </summary>
    internal const int BatchSize = 200;

    /// <summary>A file still to read, as the index has it.</summary>
    public sealed record DueFile(int Id, string FullName, int? DetailsVersion);

    /// <summary>The extensions (with their dot) of pictures and videos, as the settings list them now.</summary>
    public IReadOnlyList<string> Extensions() =>
        [
            .. classifier
                .Extensions(ItemKind.Image)
                .Concat(classifier.Extensions(ItemKind.Video))
                .Select(e => "." + e)
                .Distinct(StringComparer.OrdinalIgnoreCase),
        ];

    /// <summary>
    /// The versions a file may have and still be due: none (never read), and each before the reader's.
    /// </summary>
    private static IEnumerable<int?> DueVersions() =>
        [null, .. Enumerable.Range(1, PhotoDetailsReader.Version - 1).Select(v => (int?)v)];

    /// <summary>How many pictures and videos are due.</summary>
    public async Task<int> CountDueAsync(CancellationToken cancellationToken)
    {
        var extensions = Extensions();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db
            .Files.Where(f => EF.Constant(extensions).Contains(f.Extension))
            .Where(f => f.DetailsVersion == null || f.DetailsVersion < PhotoDetailsReader.Version)
            .CountAsync(cancellationToken);
    }

    /// <summary>Whether any picture or video is due; a seek per extension.</summary>
    public async Task<bool> AnyDueAsync(CancellationToken cancellationToken)
    {
        var extensions = Extensions();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db
            .Files.Where(f => EF.Constant(extensions).Contains(f.Extension))
            .Where(f => f.DetailsVersion == null || f.DetailsVersion < PhotoDetailsReader.Version)
            .AnyAsync(cancellationToken);
    }

    /// <summary>
    /// Every due file, a batch at a time, one extension and one version after the other, by id: what is after
    /// <c>Id</c> of the batch before, so that a file that stays due (it can't be opened) is passed.
    /// </summary>
    public async IAsyncEnumerable<IReadOnlyList<DueFile>> BatchesAsync(
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken
    )
    {
        foreach (var extension in Extensions())
        {
            foreach (var version in DueVersions())
            {
                var after = 0;
                while (await NextBatchAsync(extension, version, after, cancellationToken) is { Count: > 0 } batch)
                {
                    yield return batch;
                    after = batch[^1].Id;
                }
            }
        }
    }

    private async Task<List<DueFile>> NextBatchAsync(
        string extension,
        int? version,
        int after,
        CancellationToken cancellationToken
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        // Two forms rather than a nullable parameter, which EF would compare with an OR the index can't seek on.
        var files = version is { } read
            ? db.Files.Where(f => f.DetailsVersion == read)
            : db.Files.Where(f => f.DetailsVersion == null);
        return await files
            .AsNoTracking()
            .Where(f => f.Extension == extension && f.Id > after)
            .OrderBy(f => f.Id)
            .Take(BatchSize)
            .Select(f => new DueFile(f.Id, f.FullName, f.DetailsVersion))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Reads the batch's files and writes their details; a file read for the first time also gives its own rating to
    /// a file SFE has no rating for. Rows of another root (the library moved) are marked read with nothing.
    /// </summary>
    /// <returns>Files read (opened or not).</returns>
    public async Task<int> ReadAsync(IReadOnlyList<DueFile> batch, CancellationToken cancellationToken)
    {
        var read = new List<(DueFile File, PhotoDetails? Details)>(batch.Count);
        foreach (var file in batch)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var details = paths.ToRelative(file.FullName) is null ? PhotoDetails.None : reader.Read(file.FullName);
            read.Add((file, details));
        }

        // Written whatever happens next: the files are read.
        await WriteAsync(read, CancellationToken.None);
        return read.Count;
    }

    private async Task WriteAsync(List<(DueFile File, PhotoDetails? Details)> read, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        foreach (var (file, details) in read)
        {
            var entry = new FileEntry { Id = file.Id, FullName = file.FullName };
            db.Files.Attach(entry);
            PhotoDetailsColumns.Write(entry, details);
            PhotoDetailsColumns.MarkWritten(db.Entry(entry));
        }

        await db.SaveChangesAsync(cancellationToken);
        var firstRatings = read.Where(r => r.File.DetailsVersion is null && r.Details?.Rating is not null)
            .GroupBy(r => r.Details!.Rating!.Value, r => r.File.Id);
        foreach (var stars in firstRatings)
        {
            var ids = stars.ToList();
            // Only where SFE has none, checked in the statement itself: someone may have rated it meanwhile.
            await db
                .Files.Where(f => ids.Contains(f.Id) && f.Rating == null)
                .ExecuteUpdateAsync(s => s.SetProperty(f => f.Rating, stars.Key), cancellationToken);
        }
    }
}
