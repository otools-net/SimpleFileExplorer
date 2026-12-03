using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.Passwords;

namespace Otools.Net.Sfe.Api.Endpoints.UserAccounts;

/// <summary>
/// What the reset of an account's password takes from the container and the request (bound with
/// <c>[AsParameters]</c>; none of it is in the OpenAPI document).
/// </summary>
internal sealed record AccountResetServices(HttpContext Context, MailResets Resets, AccessService Accounts);
