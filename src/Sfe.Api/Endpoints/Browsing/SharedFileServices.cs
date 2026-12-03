using Otools.Net.Sfe.Api.Security.PlayerLinks;
using Otools.Net.Sfe.Api.Security.ServedFiles;
using Otools.Net.Sfe.Api.Tenancy;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Access.TokensAndLinks;

namespace Otools.Net.Sfe.Api.Endpoints.Browsing;

/// <summary>
/// What a shared file link (no session: the token says whose file) takes from the container and the request
/// (bound with <c>[AsParameters]</c>; none of it is in the OpenAPI document).
/// </summary>
internal sealed record SharedFileServices(
    FileLinks Links,
    AccessService Accounts,
    RightsEvaluator Rights,
    TenantRegistry Tenants,
    ServerFiles ServerFiles,
    ShareLinkStore ShareLinks,
    HttpContext Context
);
