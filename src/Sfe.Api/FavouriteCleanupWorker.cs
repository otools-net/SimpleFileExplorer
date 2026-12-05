using System.Threading.Channels;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Marking;

namespace Otools.Net.Sfe.Api;

/// <summary>
/// Removes the favourites of deleted accounts from the library's index (<see cref="FavouriteCleanup"/>, one per
/// library): those of an account deleted while the library runs, at once (<see cref="AccessChanges.AccountDeleted"/>),
/// and at start those of accounts deleted while it was stopped.
/// </summary>
public sealed class FavouriteCleanupWorker(
    FavouriteCleanup cleanup,
    AccessService accounts,
    AccessChanges changes,
    ILogger<FavouriteCleanupWorker> logger
) : BackgroundService
{
    private readonly Channel<int> _deleted = Channel.CreateUnbounded<int>();

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        changes.AccountDeleted += OnAccountDeleted;
        try
        {
            await TrySweepAsync(stoppingToken);
            await foreach (var userId in _deleted.Reader.ReadAllAsync(stoppingToken))
                await TryRemoveAsync(userId, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        finally
        {
            changes.AccountDeleted -= OnAccountDeleted;
        }
    }

    private void OnAccountDeleted(int userId) => _deleted.Writer.TryWrite(userId);

    /// <summary>
    /// The favourites of accounts that are gone, removed; a failure is logged (the index may be away).
    /// </summary>
    private async Task TrySweepAsync(CancellationToken stoppingToken)
    {
        try
        {
            var withFavourites = await cleanup.AccountsAsync(stoppingToken);
            if (withFavourites.Count == 0)
                return;
            var existing = await accounts.ExistingUserIdsAsync(withFavourites, stoppingToken);
            foreach (var userId in withFavourites.Where(id => !existing.Contains(id)))
                await TryRemoveAsync(userId, stoppingToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not look for the favourites of deleted accounts");
        }
    }

    private async Task TryRemoveAsync(int userId, CancellationToken stoppingToken)
    {
        try
        {
            var removed = await cleanup.RemoveAccountAsync(userId, stoppingToken);
            if (removed > 0)
                logger.LogInformation("Removed {Count} favourites of the deleted account {User}", removed, userId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not remove the favourites of the deleted account {User}", userId);
        }
    }
}
