using Otools.Net.Sfe.Api.Security.BearerAccess;
using Otools.Net.Sfe.Core.Access;

namespace Otools.Net.Sfe.Api.Security.JobChecks;

/// <summary>Who runs a job in a connection, where (<see cref="ConnectionJobAccess"/>).</summary>
/// <param name="Tenant">The library the job runs in.</param>
/// <param name="UserId">The account that started it; null for a visitor (never any connection).</param>
/// <param name="ConnectionId">The connection.</param>
/// <param name="Comparison">How the connection's provider compares names.</param>
/// <param name="Token">The access token the job was started with; null: a session.</param>
public sealed record ConnectionJobSubject(
    TenantInfo Tenant,
    int? UserId,
    int ConnectionId,
    StringComparison Comparison,
    JobToken? Token = null
);
