using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files.ChunkedUploads;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Search;

namespace Otools.Net.Sfe.Core.Files.Quotas;

/// <summary>
/// The storage limits of the space's home folders (agents/docs/features/quotas.md): what may still be written there,
/// counting the unfinished uploads into them, what SFE wrote, and the count of a home folder from the index. Without
/// accounts (<see cref="IQuotaBook"/> missing, as in Core's tests) there is no limit.
/// </summary>
public sealed class SpaceQuotas
{
    private readonly TenantBinding _tenant;
    private readonly LibraryPaths _paths;
    private readonly UploadRecords _uploads;
    private readonly IDbContextFactory<SfeDbContext> _dbFactory;
    private readonly IQuotaBook? _book;
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>Tells the book of every folder SFE changes, so that the home folders there are counted again.</summary>
    public SpaceQuotas(
        TenantBinding tenant,
        LibraryPaths paths,
        UploadRecords uploads,
        IDbContextFactory<SfeDbContext> dbFactory,
        LibraryBrowser browser,
        IQuotaBook? book = null
    )
    {
        (_tenant, _paths, _uploads, _dbFactory, _book) = (tenant, paths, uploads, dbFactory, book);
        if (On is { } on)
            browser.FolderChanged += folder => on.Book.Changed(on.Tenant, folder);
    }

    private (IQuotaBook Book, int Tenant)? On =>
        _book is not null && _tenant.TenantId is { } tenant ? (_book, tenant) : null;

    /// <summary>
    /// Held while an upload is checked and recorded, so that two starts at once can't both take the last room.
    /// </summary>
    public async Task<IDisposable> HoldAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        return new Release(_gate);
    }

    /// <summary>
    /// Why <paramref name="bytes"/> more can't be written at <paramref name="fullPath"/>: a home folder holding it
    /// would pass its limit, with the unfinished uploads into it (but <paramref name="exceptUpload"/>) counted whole.
    /// Null when it fits, or outside the library.
    /// </summary>
    public async Task<QuotaRefusal?> RefusalAsync(
        string fullPath,
        long bytes,
        string? exceptUpload = null,
        CancellationToken cancellationToken = default
    )
    {
        if (On is not { } on || _paths.ToRelative(fullPath) is not { } path)
            return null;
        QuotaRefusal? refusal = null;
        foreach (var room in await on.Book.LimitsAtAsync(on.Tenant, path, cancellationToken))
        {
            var left = room.LimitBytes - room.UsedBytes - Reserved(room.Home, exceptUpload);
            if (bytes > left && (refusal is null || left < refusal.LeftBytes))
                refusal = new QuotaRefusal(room.Home, room.LimitBytes, Math.Max(0, left));
        }
        return refusal;
    }

    /// <summary>
    /// The room left at <paramref name="fullPath"/> under the tightest limit holding it, with the limit; null where
    /// no limit holds.
    /// </summary>
    public async Task<(long Left, QuotaRoom Room)?> RoomAtAsync(string fullPath, CancellationToken cancellationToken)
    {
        if (On is not { } on || _paths.ToRelative(fullPath) is not { } path)
            return null;
        (long Left, QuotaRoom Room)? tightest = null;
        foreach (var room in await on.Book.LimitsAtAsync(on.Tenant, path, cancellationToken))
        {
            var left = Math.Max(0, room.LimitBytes - room.UsedBytes - Reserved(room.Home, null));
            if (tightest is null || left < tightest.Value.Left)
                tightest = (left, room);
        }
        return tightest;
    }

    /// <summary><paramref name="bytes"/> were written at <paramref name="fullPath"/> (less when negative).</summary>
    public void Wrote(string fullPath, long bytes)
    {
        if (bytes != 0 && On is { } on && _paths.ToRelative(fullPath) is { } path)
            on.Book.Wrote(on.Tenant, path, bytes);
    }

    /// <summary>The bytes of the files the index has below the home folder <paramref name="home"/>.</summary>
    public async Task<long> CountAsync(string home, CancellationToken cancellationToken)
    {
        if (!_paths.TryResolve(home, out var full))
            return 0;
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        return await db
            .Files.AsNoTracking()
            .Where(SearchPredicateBuilder.InTree<FileEntry>(db, f => f.FullName, full))
            .SumAsync(f => (long?)f.Size, cancellationToken)
            ?? 0;
    }

    /// <summary>Whether the home folder <paramref name="home"/> is a folder on the disk.</summary>
    public bool Exists(string home) => _paths.TryResolve(home, out var full) && Directory.Exists(full);

    /// <summary>
    /// The sizes of the unfinished uploads into <paramref name="home"/>: their parts are not in it yet.
    /// </summary>
    private long Reserved(string home, string? exceptUpload) =>
        _uploads
            .All()
            .Values.Where(u => u.Id != exceptUpload && FolderPolicy.IsSameOrBelow(FolderOf(u), home))
            .Sum(u => u.Size);

    private static string FolderOf(UploadInfo upload)
    {
        var slash = upload.Name.LastIndexOf('/');
        return slash < 0 ? upload.Target : Uploads.Join(upload.Target, upload.Name[..slash]);
    }

    private sealed class Release(SemaphoreSlim gate) : IDisposable
    {
        private int _done;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _done, 1) == 0)
                gate.Release();
        }
    }
}
