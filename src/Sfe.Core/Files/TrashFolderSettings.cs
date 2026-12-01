using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Tagging;

namespace Otools.Net.Sfe.Core.Files;

/// <summary>
/// What a folder deleted had of its own: its folder rules (and those below it) and its default tags, kept as JSON in
/// its trash entry and given back by a restore; forgotten when it is deleted for good.
/// </summary>
public sealed class TrashFolderSettings(
    IDbContextFactory<SfeDbContext> dbFactory,
    FolderDefaultTags defaultTags,
    TenantBinding tenant,
    ILogger<Trash> logger,
    FolderRuleService? rules = null
)
{
    /// <summary>A folder's rules and default tags, of it and below, taken into its entry; each best effort.</summary>
    internal async Task KeepAsync(int entryId, string relative)
    {
        if (rules is not null && tenant.TenantId is { } tenantId)
        {
            await TryKeepWithEntryAsync(
                entryId,
                () => rules.TakeTreeAsync(tenantId, relative, CancellationToken.None),
                t => t.Rules,
                ex =>
                    logger.LogWarning(ex, "The folder rules of {Path} could not be kept with it in the trash", relative)
            );
        }

        await TryKeepWithEntryAsync(
            entryId,
            () => defaultTags.TakeTreeAsync(relative, CancellationToken.None),
            t => t.DefaultTags,
            ex => logger.LogWarning(ex, "The default tags of {Path} could not be kept with it in the trash", relative)
        );
    }

    /// <summary>A restored folder's rules and default tags put back, each best effort.</summary>
    internal async Task GiveBackAsync(TrashEntry entry, string targetPath)
    {
        if (rules is not null && tenant.TenantId is { } tenantId)
        {
            await TryGiveBackAsync<KeptFolderRule>(
                entry.Rules,
                kept => rules.PutBackAsync(tenantId, targetPath, kept, CancellationToken.None),
                ex => logger.LogWarning(ex, "The folder rules of {Path} could not be given back", targetPath)
            );
        }
        // Before indexing: the files restored get them, as they had.
        await TryGiveBackAsync<KeptDefaultTag>(
            entry.DefaultTags,
            kept => defaultTags.PutBackAsync(targetPath, kept, CancellationToken.None),
            ex => logger.LogWarning(ex, "The default tags of {Path} could not be given back", targetPath)
        );
    }

    /// <summary>
    /// The rules and default tags of a folder deleted for good, and of the folders below it, forgotten.
    /// </summary>
    internal async Task ForgetAsync(string relative)
    {
        if (rules is not null && tenant.TenantId is { } tenantId)
            await rules.TakeTreeAsync(tenantId, relative, CancellationToken.None);
        await defaultTags.TakeTreeAsync(relative, CancellationToken.None);
    }

    /// <summary>
    /// What <paramref name="take"/> takes off the folder kept as JSON in the entry's <paramref name="column"/>;
    /// a failure is only logged.
    /// </summary>
    private async Task TryKeepWithEntryAsync<T>(
        int entryId,
        Func<Task<IReadOnlyList<T>>> take,
        Expression<Func<TrashEntry, string?>> column,
        Action<Exception> logFailure
    )
    {
        try
        {
            await KeepWithEntryAsync(entryId, take, column);
        }
        catch (Exception ex)
        {
            logFailure(ex);
        }
    }

    private async Task KeepWithEntryAsync<T>(
        int entryId,
        Func<Task<IReadOnlyList<T>>> take,
        Expression<Func<TrashEntry, string?>> column
    )
    {
        var kept = await take();
        if (kept.Count == 0)
            return;
        await using var db = await dbFactory.CreateDbContextAsync();
        await db
            .TrashEntries.Where(t => t.Id == entryId)
            .ExecuteUpdateAsync(s => s.SetProperty(column, JsonSerializer.Serialize(kept)));
    }

    /// <summary>What was kept as JSON in the entry (when anything was) handed to <paramref name="putBack"/>.</summary>
    private static async Task TryGiveBackAsync<T>(
        string? json,
        Func<List<T>, Task> putBack,
        Action<Exception> logFailure
    )
    {
        if (json is null)
            return;
        try
        {
            await putBack(JsonSerializer.Deserialize<List<T>>(json) ?? []);
        }
        catch (Exception ex)
        {
            logFailure(ex);
        }
    }
}
