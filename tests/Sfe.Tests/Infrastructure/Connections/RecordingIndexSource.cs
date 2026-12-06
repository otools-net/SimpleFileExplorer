using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.Indexing.Syncing;

namespace Otools.Net.Sfe.Tests.Infrastructure.Connections;

/// <summary>
/// A sync's calls straight to a storage (no gate), each recorded as <c>list path @cursor</c> or
/// <c>changes @cursor</c>; <see cref="FailAfter"/> makes the server "stop" after that many listing pages, and
/// <see cref="BeforeList"/> changes the provider between two pages.
/// </summary>
public sealed class RecordingIndexSource(IRemoteStorage storage) : IRemoteIndexSource
{
    public List<string> Calls { get; } = [];

    /// <summary>Listing pages answered before the next one throws (a server stopping mid-listing).</summary>
    public int? FailAfter { get; set; }

    /// <summary>
    /// Run before each listing page with its folder and cursor: someone changing the provider while the listing goes
    /// on.
    /// </summary>
    public Action<string, string?>? BeforeList { get; set; }

    public Task<RemotePage> ListAsync(string path, string? cursor, CancellationToken cancellationToken)
    {
        if (FailAfter is { } left && Calls.Count(c => c.StartsWith("list ", StringComparison.Ordinal)) >= left)
            throw new OperationCanceledException("The server stops.");
        BeforeList?.Invoke(path, cursor);
        Calls.Add($"list {path} @{cursor}");
        return storage.ListAsync(path, cursor, cancellationToken);
    }

    public Task<RemoteChanges> ChangesAsync(string? cursor, CancellationToken cancellationToken)
    {
        Calls.Add($"changes @{cursor}");
        return storage.ChangesAsync(cursor, cancellationToken);
    }
}
