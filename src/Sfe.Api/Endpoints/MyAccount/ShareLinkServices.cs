using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.Sharing;
using Otools.Net.Sfe.Core.Access.TokensAndLinks;

namespace Otools.Net.Sfe.Api.Endpoints.MyAccount;

/// <summary>
/// What the routes of an account's share links take from the container (bound with <c>[AsParameters]</c>; none of it is
/// in the OpenAPI document).
/// </summary>
internal sealed record ShareLinkServices(
    ShareLinkStore Links,
    AccessService Accounts,
    CurrentAccess Current,
    PublicShareStore PublicShares
);
