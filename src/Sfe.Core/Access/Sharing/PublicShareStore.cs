using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Access.Passwords;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Options.Accounts;

namespace Otools.Net.Sfe.Core.Access.Sharing;

/// <summary>
/// Public shares made, changed and ended by their owners (agents/docs/features/public-shares.md). The routes check the
/// targets and the owner's rights; this store keeps the rows, their token (a hash, and the secret protected for the
/// owner) and the space's rules (<see cref="PublicShareRules"/>). Every change moves <see cref="AccessChanges"/>, so
/// the anonymous routes' caches read the share again.
/// </summary>
public sealed class PublicShareStore(
    IDbContextFactory<AccessDbContext> dbFactory,
    IPublicShareProtector protector,
    PublicShareViews views,
    AccessChanges changes,
    TimeProvider clock,
    ILogger<PublicShareStore> logger
)
{
    /// <summary>Makes a share; answers it with its link, or why it can't be made.</summary>
    public async Task<PublicShareResult> CreateAsync(
        PublicShareDraft draft,
        ShareOptions options,
        CancellationToken cancellationToken
    )
    {
        if (CheckPassword(draft.Password) is { } passwordError)
            return PublicShareResult.Refused(passwordError);
        var now = clock.GetUtcNow().UtcDateTime;
        var share = NewShare(draft, now);
        if (PublicShareRules.Error(share, options, now, expiryChanged: true) is { } error)
            return PublicShareResult.Refused(error);
        GiveAddress(share);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await SaveNewAsync(db, share, draft.Items, cancellationToken);
        changes.Changed();
        logger.LogInformation(
            "Public shares: share #{Id} of {Target} made by account {Account}",
            share.Id,
            TargetOf(share, draft),
            share.UserId
        );
        return new PublicShareResult(await ViewAsync(db, share.Id, cancellationToken), null);
    }

    /// <summary>
    /// Changes one of the account's shares still in force; null and null when it has none of that id (or it ended).
    /// </summary>
    public async Task<PublicShareResult> ChangeAsync(
        int userId,
        long id,
        PublicShareChange change,
        ShareOptions options,
        CancellationToken cancellationToken
    )
    {
        if (!change.RemovePassword && CheckPassword(change.Password) is { } passwordError)
            return PublicShareResult.Refused(passwordError);
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var share = await db.PublicShares.FirstOrDefaultAsync(
            s => s.Id == id && s.UserId == userId && s.Ended == null,
            cancellationToken
        );
        if (share is null)
            return new PublicShareResult(null, null);

        var now = clock.GetUtcNow().UtcDateTime;
        Apply(share, change);
        var expiryChanged = change.NoExpiry || change.Expires is not null;
        if (PublicShareRules.Error(share, options, now, expiryChanged) is { } error)
            return PublicShareResult.Refused(error);

        await db.SaveChangesAsync(cancellationToken);
        changes.Changed();
        logger.LogInformation("Public shares: share #{Id} changed by its owner, account {Account}", id, userId);
        return new PublicShareResult(await ViewAsync(db, id, cancellationToken), null);
    }

    /// <summary>Ends one of the account's shares; false when it has none of that id still in force.</summary>
    public async Task<bool> EndOwnAsync(int userId, long id, CancellationToken cancellationToken)
    {
        var ended = await EndWhereAsync(s => s.Id == id && s.UserId == userId, cancellationToken);
        if (ended > 0)
            logger.LogInformation("Public shares: share #{Id} ended by its owner, account {Account}", id, userId);
        return ended > 0;
    }

    /// <summary>
    /// Ends a share of the space <paramref name="tenantId"/> (every space's when null: server administrators); false
    /// when there is none of that id still in force.
    /// </summary>
    public async Task<bool> EndInSpaceAsync(int? tenantId, long id, CancellationToken cancellationToken) =>
        await EndWhereAsync(s => s.Id == id && (tenantId == null || s.TenantId == tenantId), cancellationToken) > 0;

    /// <summary>Ends every share of the account still in force; answers how many.</summary>
    public Task<int> EndAllOfAccountAsync(int userId, CancellationToken cancellationToken) =>
        EndWhereAsync(s => s.UserId == userId, cancellationToken);

    /// <summary>Removes the rows of shares ended or expired for 30 days (their links are refused anyway).</summary>
    public async Task<int> SweepAsync(CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var limit = clock.GetUtcNow().UtcDateTime.AddDays(-30);
        return await db
            .PublicShares.Where(s => s.Ended < limit || s.Expires < limit)
            .ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>
    /// The shares matching <paramref name="which"/> still in force ended (revoked); answers how many.
    /// </summary>
    private async Task<int> EndWhereAsync(
        System.Linq.Expressions.Expression<Func<PublicShare, bool>> which,
        CancellationToken cancellationToken
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;
        var ended = await db
            .PublicShares.Where(which)
            .Where(s => s.Ended == null)
            .ExecuteUpdateAsync(
                s =>
                    s.SetProperty(x => x.Ended, now)
                        .SetProperty(x => x.EndReason, PublicShareEndReason.Revoked)
                        .SetProperty(x => x.PassStamp, x => x.PassStamp + 1),
                cancellationToken
            );
        if (ended > 0)
            changes.Changed();
        return ended;
    }

    /// <summary>The new share and its items saved together (its id is needed by the items).</summary>
    private static async Task SaveNewAsync(
        AccessDbContext db,
        PublicShare share,
        IReadOnlyList<string> items,
        CancellationToken cancellationToken
    )
    {
        // SQL Server and PostgreSQL retry on failure: an explicit transaction runs inside the execution strategy.
        await db
            .Database.CreateExecutionStrategy()
            .ExecuteAsync(async () =>
            {
                db.ChangeTracker.Clear();
                share.Id = 0;
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
                db.PublicShares.Add(share);
                await db.SaveChangesAsync(cancellationToken);
                db.PublicShareItems.AddRange(
                    items.Select(
                        (path, position) =>
                            new PublicShareItem
                            {
                                ShareId = share.Id,
                                Position = position,
                                Path = path,
                            }
                    )
                );
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            });
    }

    /// <summary>Why a new password can't be one; null when there is none or it is fine.</summary>
    private static string? CheckPassword(string? password) =>
        string.IsNullOrEmpty(password) ? null : PublicShareRules.PasswordError(password);

    /// <summary>The row of a draft, without its address yet.</summary>
    private static PublicShare NewShare(PublicShareDraft draft, DateTime now) =>
        new()
        {
            TenantId = draft.TenantId,
            UserId = draft.UserId,
            Kind = draft.Kind,
            Path = draft.Kind is PublicShareKind.Items or PublicShareKind.Collection ? null : draft.Path,
            CollectionId = draft.Kind == PublicShareKind.Collection ? draft.CollectionId : null,
            Label = LabelOf(draft.Label),
            PasswordHash = string.IsNullOrEmpty(draft.Password) ? null : PasswordHashing.Hash(draft.Password),
            // Guests of a drop link see nothing: no downloads, no folders.
            AllowDownload = draft.AllowDownload && draft.Kind != PublicShareKind.Drop,
            ShowSubfolders = draft.ShowSubfolders && HasFolders(draft.Kind),
            DownloadLimit = draft.Kind == PublicShareKind.Drop ? null : draft.DownloadLimit,
            DropLimit = draft.Kind == PublicShareKind.Drop ? draft.DropLimit : null,
            DropFileLimit = draft.Kind == PublicShareKind.Drop ? draft.DropFileLimit : null,
            Created = now,
            Expires = draft.Expires,
        };

    /// <summary>
    /// Guests of a link of this kind may meet folders (a collection holds files only; a drop shows none).
    /// </summary>
    private static bool HasFolders(PublicShareKind kind) =>
        kind is not (PublicShareKind.Drop or PublicShareKind.Collection);

    /// <summary>What a new share gives, as the log names it.</summary>
    private static string TargetOf(PublicShare share, PublicShareDraft draft) =>
        share.Path
        ?? (share.CollectionId is { } collection ? $"collection #{collection}" : $"{draft.Items.Count} items");

    /// <summary>The owner's changes written into the row; a new password or address ends every guest's pass.</summary>
    private void Apply(PublicShare share, PublicShareChange change)
    {
        if (change.Label is not null)
            share.Label = LabelOf(change.Label);
        if (change.NoExpiry || change.Expires is not null)
            share.Expires = change.NoExpiry ? null : change.Expires;
        if (share.Kind == PublicShareKind.Drop)
            ApplyDrop(share, change);
        else
            ApplyReading(share, change);
        ApplyPassword(share, change);
        if (change.NewAddress)
        {
            GiveAddress(share);
            share.PassStamp++;
        }
    }

    /// <summary>The options of a link guests read through.</summary>
    private static void ApplyReading(PublicShare share, PublicShareChange change)
    {
        share.AllowDownload = change.AllowDownload ?? share.AllowDownload;
        share.ShowSubfolders = HasFolders(share.Kind) && (change.ShowSubfolders ?? share.ShowSubfolders);
        if (change.NoDownloadLimit || change.DownloadLimit is not null)
            share.DownloadLimit = change.NoDownloadLimit ? null : change.DownloadLimit;
    }

    /// <summary>The limits of a drop link (its reading options stay off).</summary>
    private static void ApplyDrop(PublicShare share, PublicShareChange change)
    {
        share.DropLimit = change.DropLimit ?? share.DropLimit;
        if (change.NoDropFileLimit || change.DropFileLimit is not null)
            share.DropFileLimit = change.NoDropFileLimit ? null : change.DropFileLimit;
    }

    /// <summary>A password removed or replaced: guests who opened the share open it again.</summary>
    private static void ApplyPassword(PublicShare share, PublicShareChange change)
    {
        if (change.RemovePassword)
        {
            share.PasswordHash = null;
            share.PassStamp++;
        }
        else if (!string.IsNullOrEmpty(change.Password))
        {
            share.PasswordHash = PasswordHashing.Hash(change.Password);
            share.PassStamp++;
        }
    }

    /// <summary>A new random lookup and secret for the share; the secret kept protected for its owner.</summary>
    private void GiveAddress(PublicShare share)
    {
        var (lookup, secret, hash) = PublicShareToken.New();
        share.Lookup = lookup;
        share.SecretHash = hash;
        share.SecretProtected = protector.Protect(secret);
    }

    private static string? LabelOf(string? label) => string.IsNullOrWhiteSpace(label) ? null : label.Trim();

    /// <summary>The share as its owner sees it, link included.</summary>
    private async Task<PublicShareInfo> ViewAsync(AccessDbContext db, long id, CancellationToken cancellationToken)
    {
        var row = await PublicShareViews
            .Rows(db, db.PublicShares.AsNoTracking().Where(s => s.Id == id))
            .SingleAsync(cancellationToken);
        return views.Of(row, withLink: true);
    }
}
