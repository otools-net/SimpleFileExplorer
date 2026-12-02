using Otools.Net.Sfe.Api.Endpoints.ConnectionFiles;
using Otools.Net.Sfe.Api.Endpoints.ConnectionWrites;
using Otools.Net.Sfe.Core.Sync.Jobs;
using Otools.Net.Sfe.Core.Sync.Runs;
using Otools.Net.Sfe.Core.Tasks;

namespace Otools.Net.Sfe.Api.Endpoints.SyncJobs;

/// <summary>What the sync jobs' routes work with: the jobs, their runs, what transfers open sides with.</summary>
internal sealed record SyncServices(
    SyncJobStore Store,
    SyncRunner Runner,
    ConnectionFileServices Connections,
    TransferServices Transfers,
    TransferAccessServices Access,
    TaskScheduleService Schedules
);
