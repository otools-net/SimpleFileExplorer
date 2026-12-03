using Otools.Net.Sfe.Api.Security.BearerAccess;
using Otools.Net.Sfe.Api.Security.JobChecks;
using Otools.Net.Sfe.Api.Security.ServedFiles;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Connections.ItemChanges;
using Otools.Net.Sfe.Core.Connections.Listings;
using Otools.Net.Sfe.Core.Connections.Rules;
using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.Files.Jobs;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Transfers;
using Otools.Net.Sfe.Core.Transfers.Jobs;
using Otools.Net.Sfe.Core.Transfers.LibrarySide;

namespace Otools.Net.Sfe.Api.Endpoints.ConnectionWrites;

/// <summary>A move or copy between the library and a connection, or between two connections.</summary>
/// <param name="Kind"><c>move</c> or <c>copy</c>.</param>
/// <param name="From">Where the items are.</param>
/// <param name="To">The folder they go into.</param>
/// <param name="Conflicts">What to do on a name clash; <c>ask</c> waits for an answer (the job's question).</param>
public sealed record TransferRequest(
    string? Kind,
    TransferSide? From,
    TransferTarget? To,
    ConflictChoice Conflicts = ConflictChoice.Ask
);

/// <param name="Connection">The connection; null for the library.</param>
/// <param name="Paths">The files and folders, relative to the library's root or the connection's.</param>
public sealed record TransferSide(int? Connection, IReadOnlyList<string>? Paths);

/// <param name="Connection">The connection; null for the library.</param>
/// <param name="Path">The folder, relative to the library's root or the connection's (empty: the root).</param>
public sealed record TransferTarget(int? Connection, string? Path);

/// <summary>What the route of transfers starts jobs with (bound with <c>[AsParameters]</c>).</summary>
internal sealed record TransferServices(
    TransferJobs Jobs,
    LibraryTransfers Library,
    TransferCalls Calls,
    RemoteListings Listings,
    AccessChanges Changes,
    ConnectionRuleService Rules,
    ConnectionChanges Written,
    TransferTagSides Tags
);

/// <summary>
/// What the person's access to the library's side is read with as the job runs (<see cref="FileJobAccess"/>; bound
/// with <c>[AsParameters]</c>).
/// </summary>
internal sealed record TransferAccessServices(
    AccessService Accounts,
    RightsEvaluator Rights,
    LibraryPaths Paths,
    ServerFiles ServerFiles,
    WorkFolder Work
)
{
    /// <summary>The person's access to the library, read again as a job runs.</summary>
    public FileJobAccess JobAccess(TenantInfo tenant, int? userId, JobToken? token) =>
        new(Accounts, Rights, Paths, ServerFiles, Work, tenant, userId, token);
}
