using Otools.Net.Sfe.Api.Endpoints.ConnectionFiles;
using Otools.Net.Sfe.Api.Endpoints.ConnectionWrites;
using Otools.Net.Sfe.Api.Security.ServedFiles;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Sync.Jobs;
using Otools.Net.Sfe.Core.Sync.RunFiles;
using Otools.Net.Sfe.Core.Sync.Runs;
using Otools.Net.Sfe.Core.Tasks;

namespace Otools.Net.Sfe.Api.Endpoints.SyncJobs;

/// <summary>
/// The services of a sync job's route that saves or runs it, next to <see cref="ConnectionFileServices"/> and
/// <see cref="TransferServices"/> (bound with <c>[AsParameters]</c>: no property name shared with them).
/// </summary>
internal sealed record SyncRouteServices(
    SyncJobStore Store,
    SyncRunner Runner,
    SyncFiles Files,
    AccessService Accounts,
    RightsEvaluator Rights,
    LibraryPaths Paths,
    ServerFiles ServerFiles,
    WorkFolder Work,
    TaskScheduleService Schedules
)
{
    public SyncServices With(ConnectionFileServices connections, TransferServices transfers) =>
        new(
            Store,
            Runner,
            connections,
            transfers,
            new TransferAccessServices(Accounts, Rights, Paths, ServerFiles, Work),
            Schedules
        );
}
