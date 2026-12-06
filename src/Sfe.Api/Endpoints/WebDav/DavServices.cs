using Otools.Net.Sfe.Api.Endpoints.Browsing;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.ServedFiles;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>What the network drive's route takes from the container (bound with <c>[AsParameters]</c>).</summary>
internal sealed record DavServices(
    DavSpaces Spaces,
    CurrentAccess Current,
    ServerFiles ServerFiles,
    StorageUsageCache Quotas,
    ShareGates Gates,
    ILogger<DavServices> Logger
);
