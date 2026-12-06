using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Indexing.Music;

/// <summary>
/// The index's work of the "Read music tags" task (<see cref="MusicTagsTask"/>): which audio files still lack the tags
/// of the current reader, read a batch at a time through <c>IX_Files_Extension_MusicTagsVersion_Id</c> (one
/// extension, one version, by id), never the whole index at once.
/// </summary>
public sealed class MusicTagsBackfill(
    IDbContextFactory<SfeDbContext> dbFactory,
    MediaClassifier classifier,
    LibraryPaths paths,
    MusicTagsReader reader
)
{
    /// <summary>Files read, then written, at a time: a short write, so scans and tagging go on meanwhile.</summary>
    internal const int BatchSize = 200;

    /// <summary>A file still to read, as the index has it.</summary>
    public sealed record DueFile(int Id, string FullName);

    /// <summary>The extensions (with their dot) of audio files, as the settings list them now.</summary>
    public IReadOnlyList<string> Extensions() => [.. classifier.Extensions(ItemKind.Audio).Select(e => "." + e)];

    /// <summary>The versions of a file still due: none (never read), and each before the reader's.</summary>
    private static IEnumerable<int?> DueVersions() =>
        [null, .. Enumerable.Range(1, MusicTagsReader.Version - 1).Select(v => (int?)v)];

    /// <summary>How many audio files are due.</summary>
    public async Task<int> CountDueAsync(CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await Due(db).CountAsync(cancellationToken);
    }

    /// <summary>Whether any audio file is due; a seek per extension.</summary>
    public async Task<bool> AnyDueAsync(CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await Due(db).AnyAsync(cancellationToken);
    }

    private IQueryable<FileEntry> Due(SfeDbContext db)
    {
        var extensions = Extensions();
        return db
            .Files.Where(f => EF.Constant(extensions).Contains(f.Extension))
            .Where(f => f.MusicTagsVersion == null || f.MusicTagsVersion < MusicTagsReader.Version);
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
            ? db.Files.Where(f => f.MusicTagsVersion == read)
            : db.Files.Where(f => f.MusicTagsVersion == null);
        return await files
            .AsNoTracking()
            .Where(f => f.Extension == extension && f.Id > after)
            .OrderBy(f => f.Id)
            .Take(BatchSize)
            .Select(f => new DueFile(f.Id, f.FullName))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Reads the batch's files and writes their tags. Rows of another root (the library moved) are marked read with
    /// nothing.
    /// </summary>
    /// <returns>Files read (opened or not).</returns>
    public async Task<int> ReadAsync(IReadOnlyList<DueFile> batch, CancellationToken cancellationToken)
    {
        var read = new List<(DueFile File, MusicTags? Tags)>(batch.Count);
        foreach (var file in batch)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var tags = paths.ToRelative(file.FullName) is null ? MusicTags.None : reader.Read(file.FullName);
            read.Add((file, tags));
        }

        // Written whatever happens next: the files are read.
        await using var db = await dbFactory.CreateDbContextAsync(CancellationToken.None);
        foreach (var (file, tags) in read)
        {
            var entry = new FileEntry { Id = file.Id, FullName = file.FullName };
            db.Files.Attach(entry);
            MusicTagsColumns.Write(entry, tags);
            MusicTagsColumns.MarkWritten(db.Entry(entry));
        }
        await db.SaveChangesAsync(CancellationToken.None);
        return read.Count;
    }
}
