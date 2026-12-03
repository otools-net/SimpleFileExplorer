using Otools.Net.Sfe.Core.Access.RightSets;

namespace Otools.Net.Sfe.Api.Endpoints.UserAccounts;

/// <summary>The rights there are, and which are switched off.</summary>
/// <param name="Rights">Every right, with its name and description.</param>
/// <param name="DisabledByServer">Rights the server switches off for everyone (<c>Sfe:Rights:Disabled</c>).</param>
/// <param name="DisabledInTenant">Rights switched off in the space asked about by a server administrator.</param>
public sealed record RightsCatalogInfo(
    IReadOnlyList<RightDefinition> Rights,
    IReadOnlyList<string> DisabledByServer,
    IReadOnlyList<string> DisabledInTenant
);

/// <summary>How a library lets people in.</summary>
/// <param name="Id">The library's id.</param>
/// <param name="Name">Its name.</param>
/// <param name="GuestAccess">Visitors without an account may browse it.</param>
/// <param name="AnonymousGuestsAllowed">The server lets spaces open to visitors without an account
/// (<c>Sfe:Security:AnonymousGuests</c>).</param>
/// <param name="DisabledRights">The rights nobody gets in it.</param>
public sealed record TenantAccessInfo(
    int Id,
    string Name,
    bool GuestAccess,
    bool AnonymousGuestsAllowed,
    IReadOnlyList<string> DisabledRights
);

/// <summary>Lets visitors without an account in, or not.</summary>
/// <param name="GuestAccess">Visitors without an account may browse the library.</param>
public sealed record GuestAccessChange(bool GuestAccess);
