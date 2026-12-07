using Otools.Net.Sfe.Api.Endpoints.Browsing;
using Otools.Net.Sfe.Core.Files.DiskAccess;
using Otools.Net.Sfe.Core.Files.Quotas;
using Otools.Net.Sfe.Core.Files.TrashBin;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// The quota properties of a folder (RFC 4331): its volume's space, read as the storage bar reads it and shared with
/// it (<see cref="StorageUsageCache"/>), minus the free space copies and uploads keep; inside a home folder with a
/// storage limit (agents/docs/features/quotas.md), what the folder holds and the room its limit leaves, when that is
/// less. Read once per PROPFIND, for the folder asked and its sub-folders alike.
/// </summary>
public static class DavQuotas
{
    private static readonly TimeSpan DiskWait = TimeSpan.FromSeconds(5);

    /// <summary>The quota of <paramref name="folder"/>: its volume's, or its home folder's limit.</summary>
    public static async Task<DavQuota?> OfAsync(
        DavSpace space,
        DavPlace folder,
        StorageUsageCache cache,
        CancellationToken cancellationToken
    )
    {
        var disk = await OfVolumeAsync(space, folder, cache, cancellationToken);
        var quotas = space.Services.GetRequiredService<SpaceQuotas>();
        if (await quotas.RoomAtAsync(folder.Info.FullName, cancellationToken) is not { } room)
            return disk;
        var available = disk is null ? room.Left : Math.Min(room.Left, disk.Available);
        return new DavQuota(room.Room.UsedBytes, available);
    }

    /// <summary>
    /// The quota of <paramref name="folder"/>'s volume; null when the volume doesn't tell, or is slow.
    /// </summary>
    private static async Task<DavQuota?> OfVolumeAsync(
        DavSpace space,
        DavPlace folder,
        StorageUsageCache cache,
        CancellationToken cancellationToken
    )
    {
        var root = space.Paths.Root;
        var changes = space.Browser.Changes + space.Services.GetRequiredService<TrashChanges>().EntryChanges;
        StorageUsage usage;
        try
        {
            usage = await Task.Run(() => Read(cache, root, folder.Info.FullName, changes), cancellationToken)
                .WaitAsync(DiskWait, cancellationToken);
        }
        catch (TimeoutException)
        {
            return null;
        }
        if (usage is not { Reported: true, Used: { } used, Free: { } free })
            return null;
        var margin = space.Options.Files.MinimumFreeSpaceMegabytes * 1024L * 1024L;
        return new DavQuota(used, Math.Max(0, free - margin));
    }

    private static StorageUsage Read(StorageUsageCache cache, string root, string folder, long changes)
    {
        var volume = DiskSpace.VolumeFolder(root, folder);
        var key = $"library:{root}|{volume}";
        return cache.Find(key, changes) ?? cache.Keep(key, DiskSpace.Of(volume), changes);
    }

    /// <summary>Whether <paramref name="ask"/> names a quota property: only then is the volume read.</summary>
    public static bool AreAsked(DavPropfind ask) =>
        ask.Names.Contains(DavProperties.QuotaUsed) || ask.Names.Contains(DavProperties.QuotaAvailable);
}
