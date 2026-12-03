using Microsoft.AspNetCore.Mvc;

namespace Otools.Net.Sfe.Api.Endpoints.SyncJobs;

/// <summary>A page of a dry run's list (query of <c>GET api/sync-jobs/{id}/dry-run</c>).</summary>
/// <param name="After">Where the page starts: the <c>next</c> of the page before; none for the first.</param>
/// <param name="Limit">Lines at most (default 200, at most 1,000).</param>
internal sealed record SyncDryRunQuery([FromQuery(Name = "after")] long? After, [FromQuery(Name = "limit")] int? Limit);
