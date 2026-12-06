using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Thumbnails;

namespace Otools.Net.Sfe.Core.Indexing.PictureHashes;

/// <summary>
/// The index's work of the "Hash pictures" task (<see cref="PictureHashTask"/>): which pictures still lack the hash of
/// the current <see cref="PictureHash.Version"/>, read a batch at a time through
/// <c>IX_Files_Extension_PictureHashVersion_Id</c> (one extension, one version, by id), never the whole index at once.
/// Each picture is hashed from its thumbnail, made first when it has none (and kept, as a listing would).
/// </summary>
public sealed class PictureHashBackfill(
    IDbContextFactory<SfeDbContext> dbFactory,
    MediaClassifier classifier,
    LibraryPaths paths,
    ThumbnailService thumbnails,
    PictureHashReader reader
)
{
    /// <summary>
    /// Pictures hashed, then written, at a time: making their missing thumbnails takes a few seconds, the write is
    /// short.
    /// </summary>
    internal const int BatchSize = 50;

    /// <summary>A picture still to hash, as the index has it.</summary>
    public sealed record DueFile(int Id, string FullName);

    /// <summary>Hashes can be made: thumbnails are on and ffmpeg is found.</summary>
    public bool CanHash => thumbnails.IsAvailable;

    /// <summary>The extensions (with their dot) of pictures, as the settings list them now.</summary>
    public IReadOnlyList<string> Extensions() =>
        [.. classifier.Extensions(ItemKind.Image).Select(e => "." + e).Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    /// The versions a picture may have and still be due: none (never hashed), and each before the current one.
    /// </summary>
    private static IEnumerable<int?> DueVersions() =>
        [null, .. Enumerable.Range(1, PictureHash.Version - 1).Select(v => (int?)v)];

    /// <summary>How many pictures are due.</summary>
    public async Task<int> CountDueAsync(CancellationToken cancellationToken)
    {
        var extensions = Extensions();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db
            .Files.Where(f => EF.Constant(extensions).Contains(f.Extension))
            .Where(f => f.PictureHashVersion == null || f.PictureHashVersion < PictureHash.Version)
            .CountAsync(cancellationToken);
    }

    /// <summary>Whether any picture is due; a seek per extension.</summary>
    public async Task<bool> AnyDueAsync(CancellationToken cancellationToken)
    {
        var extensions = Extensions();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db
            .Files.Where(f => EF.Constant(extensions).Contains(f.Extension))
            .Where(f => f.PictureHashVersion == null || f.PictureHashVersion < PictureHash.Version)
            .AnyAsync(cancellationToken);
    }

    /// <summary>
    /// Every due picture, a batch at a time, one extension and one version after the other, by id: what is after
    /// <c>Id</c> of the batch before, so that a picture that stays due (its file is gone) is passed.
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
        var files = version is { } hashed
            ? db.Files.Where(f => f.PictureHashVersion == hashed)
            : db.Files.Where(f => f.PictureHashVersion == null);
        return await files
            .AsNoTracking()
            .Where(f => f.Extension == extension && f.Id > after)
            .OrderBy(f => f.Id)
            .Take(BatchSize)
            .Select(f => new DueFile(f.Id, f.FullName))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Hashes the batch's pictures and writes their hashes. A picture without thumbnail (none can be made, its folder
    /// is left out of thumbnails) or with a flat one is marked hashed with no hash; one whose file is gone stays due
    /// (the next scan removes its row); rows of another root (the library moved) are marked hashed with nothing.
    /// </summary>
    /// <returns>Pictures hashed (with a hash or none).</returns>
    public async Task<int> HashAsync(IReadOnlyList<DueFile> batch, CancellationToken cancellationToken)
    {
        var found = new List<(DueFile File, string? Thumbnail)>(batch.Count);
        foreach (var file in batch)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (paths.ToRelative(file.FullName) is not { } relative)
                found.Add((file, null));
            else if (File.Exists(file.FullName))
                found.Add((file, await thumbnails.GetAsync(relative, cancellationToken)));
        }

        List<string> made = [.. found.Select(f => f.Thumbnail).OfType<string>()];
        var hashes = await reader.HashAsync(made, cancellationToken);
        var next = 0;
        List<(DueFile File, long? Hash)> written =
        [
            .. found.Select(f => (f.File, f.Thumbnail is null ? null : hashes[next++])),
        ];

        // Written whatever happens next: the pictures are hashed.
        await WriteAsync(written, CancellationToken.None);
        return written.Count;
    }

    private async Task WriteAsync(List<(DueFile File, long? Hash)> hashed, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        foreach (var (file, hash) in hashed)
        {
            var entry = new FileEntry { Id = file.Id, FullName = file.FullName };
            db.Files.Attach(entry);
            entry.PictureHash = hash;
            entry.PictureHashVersion = PictureHash.Version;
            MarkWritten(db.Entry(entry));
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Marks the hash columns of an entry attached without them as written: a null hash too (attached as null, EF
    /// would see no change).
    /// </summary>
    public static void MarkWritten(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<FileEntry> entry)
    {
        entry.Property(f => f.PictureHash).IsModified = true;
        entry.Property(f => f.PictureHashVersion).IsModified = true;
    }
}
