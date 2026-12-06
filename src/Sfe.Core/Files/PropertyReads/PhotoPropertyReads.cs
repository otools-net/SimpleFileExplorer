using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Indexing.PhotoMetadata;
using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Core.Files.PropertyReads;

/// <summary>
/// The photo details that a file's properties show (<see cref="PhotoProperties"/>): its metadata read now, bounded as
/// scans read it (<see cref="PhotoDetailsReader"/>: 16 MB, 10 s), so that the lens, exposure, title and keywords,
/// which the index doesn't keep, are shown too; the index's columns when the file can't be opened.
/// </summary>
public sealed class PhotoPropertyReads(
    PhotoDetailsReader reader,
    MediaClassifier classifier,
    IDbContextFactory<SfeDbContext> dbFactory
)
{
    /// <summary>The details of the file at <paramref name="fullPath"/>; none for a file that isn't a picture or
    /// video.</summary>
    public async Task<PhotoProperties> ReadAsync(string fullPath, CancellationToken cancellationToken = default)
    {
        if (!PhotoDetailsReader.Reads(classifier.Classify(Path.GetExtension(fullPath))))
            return PhotoProperties.None;

        // The reader is synchronous: off the request's thread.
        var details = await Task.Run(() => reader.Read(fullPath), cancellationToken);
        if (details is not null)
            return PhotoProperties.Of(details);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = await db.Files.AsNoTracking().FirstOrDefaultAsync(f => f.FullName == fullPath, cancellationToken);
        return row is null ? PhotoProperties.None : PhotoProperties.Of(row);
    }

    /// <summary>
    /// What the index kept of the picture or video at <paramref name="fullPath"/> (date, camera, ISO, place), without
    /// reading the file: the details panel shows it at once (agents/docs/features/details-panel.md). Null for a file
    /// that isn't a picture or video, isn't indexed, or whose details no scan has read yet.
    /// </summary>
    public async Task<PhotoProperties?> IndexedAsync(string fullPath, CancellationToken cancellationToken = default)
    {
        if (!PhotoDetailsReader.Reads(classifier.Classify(Path.GetExtension(fullPath))))
            return null;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = await db.Files.AsNoTracking().FirstOrDefaultAsync(f => f.FullName == fullPath, cancellationToken);
        return row is { DetailsVersion: not null } ? PhotoProperties.Of(row) : null;
    }
}
