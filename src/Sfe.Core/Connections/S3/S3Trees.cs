namespace Otools.Net.Sfe.Core.Connections.S3;

/// <summary>
/// Folders as S3 holds them, a prefix of keys: a folder moved, renamed or copied is each of its objects copied (and
/// then deleted), within bounds (<see cref="S3Limits.TreeItems"/>, <see cref="S3Limits.DeleteItems"/>) checked before
/// anything is changed; a folder left empty keeps a marker, so it doesn't vanish with its last item.
/// </summary>
internal sealed class S3Trees(S3Objects objects, S3Copies copies, S3Limits limits)
{
    /// <summary>
    /// The objects under <paramref name="prefix"/>, at most <paramref name="limit"/>: a folder holding more is
    /// <see cref="RemoteErrorKind.Refused"/>, nothing changed, saying how to do it.
    /// </summary>
    /// <param name="prefix">The folder's prefix.</param>
    /// <param name="limit">The most objects the work may take.</param>
    /// <param name="work">What SFE does with each object, for the message (<c>copies</c>, <c>deletes</c>).</param>
    /// <param name="cancellationToken">Ends the wait.</param>
    public async Task<List<S3Object>> CollectAsync(
        string prefix,
        int limit,
        string work,
        CancellationToken cancellationToken
    )
    {
        var found = new List<S3Object>();
        string? token = null;
        do
        {
            var page = await S3Listings.ListAsync(objects.Api, prefix, false, token, cancellationToken);
            found.AddRange(page.Objects);
            if (found.Count > limit)
            {
                throw new RemoteStorageException(RemoteErrorKind.Refused, TooManyItems(limit, work));
            }
            token = page.Next;
        } while (token is not null);
        return found;
    }

    /// <summary>
    /// Copies <paramref name="items"/> (all under <paramref name="from"/>) to the same keys under
    /// <paramref name="to"/>, a few at once; on a failure, the copies made or started are deleted again.
    /// </summary>
    public async Task CopyAsync(
        IReadOnlyList<S3Object> items,
        string from,
        string to,
        CancellationToken cancellationToken
    )
    {
        var made = new System.Collections.Concurrent.ConcurrentBag<string>();
        try
        {
            await Parallel.ForEachAsync(
                items,
                new ParallelOptions
                {
                    MaxDegreeOfParallelism = limits.CopiesAtOnce,
                    CancellationToken = cancellationToken,
                },
                async (item, token) =>
                {
                    var key = to + item.Key[from.Length..];
                    // Counted before it is asked for: a copy called off while its answer is on the way may be made
                    // all the same. Deleting a key that was never made does nothing.
                    made.Add(key);
                    await copies.CopyAsync(item, key, token);
                }
            );
        }
        catch
        {
            await DeleteQuietlyAsync([.. made]);
            throw;
        }
    }

    /// <summary>Deletes objects, <see cref="S3Objects.DeleteBatch"/> per request.</summary>
    public async Task DeleteAsync(IEnumerable<string> keys, CancellationToken cancellationToken)
    {
        foreach (var batch in keys.Chunk(S3Objects.DeleteBatch))
            await objects.DeleteManyAsync(batch, cancellationToken);
    }

    /// <summary>
    /// Puts a marker in the folder at <paramref name="full"/> when nothing is left in it (an item moved or deleted
    /// out of it), so that it stays; never for the bucket's top.
    /// </summary>
    public async Task KeepFolderAsync(string full, CancellationToken cancellationToken)
    {
        if (full.Length == 0)
            return;
        var prefix = S3Entry.PrefixOf(full);
        if (!await S3Listings.AnyAsync(objects.Api, prefix, cancellationToken))
            await objects.PutAsync(prefix, null, 0, cancellationToken);
    }

    private static string TooManyItems(int limit, string work)
    {
        var most = limit.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        return $"The folder holds more than {most} items. An S3 storage has no real folders, so SFE {work} each "
            + $"item on its own, and it does that only for folders of up to {most} items. Work on smaller parts of "
            + "the folder, or use the storage's own tools.";
    }

    private async Task DeleteQuietlyAsync(IReadOnlyList<string> keys)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(1));
            await DeleteAsync(keys, timeout.Token);
        }
        catch (Exception error) when (error is RemoteStorageException or OperationCanceledException) { }
    }
}
