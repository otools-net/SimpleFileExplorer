using Microsoft.AspNetCore.Mvc;

namespace Otools.Net.Sfe.Api.Endpoints.SyncJobs;

/// <summary>How a sync job's run goes (query of <c>POST api/sync-jobs/{id}/run</c>).</summary>
/// <param name="DryRun">Writes nothing: lists what the run would copy, replace and delete.</param>
/// <param name="AllowDeletes">A mirror's deletes go ahead past the job's guards.</param>
internal sealed record SyncRunQuery(
    [FromQuery(Name = "dryRun")] bool? DryRun,
    [FromQuery(Name = "allowDeletes")] bool? AllowDeletes
);
