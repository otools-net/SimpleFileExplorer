using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.InstallChecks;
using Otools.Net.Sfe.Core.Access.Sharing;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Options.Accounts;

namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>
/// What the routes of public shares take from the container (bound with <c>[AsParameters]</c>; none of it is in the
/// OpenAPI document): the shares, the caller's access, the space's settings and the server's mode.
/// </summary>
internal sealed record PublicShareServices(
    PublicShareStore Store,
    PublicShareQueries Queries,
    ShareCollectionNames CollectionNames,
    CurrentAccess Current,
    IOptionsMonitor<SfeOptions> Options,
    IConfiguration Configuration
)
{
    /// <summary>The space's share settings now.</summary>
    public ShareOptions Shares => Options.CurrentValue.Shares;

    /// <summary>
    /// Whether the space allows public shares now: its setting on, and the server not in Local mode (it answers
    /// its own computer only, so a link would open nowhere else).
    /// </summary>
    public bool SharesOn => Shares.Enabled && !ServerModes.IsLocal(Configuration);
}
