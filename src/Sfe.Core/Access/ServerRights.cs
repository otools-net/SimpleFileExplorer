using static Otools.Net.Sfe.Core.Access.RightBuilders;

namespace Otools.Net.Sfe.Core.Access;

/// <summary>
/// The server-wide rights of its administrators: a part of <see cref="RightCatalog.All"/>, in its order.
/// </summary>
internal static class ServerRights
{
    public static IReadOnlyList<RightDefinition> All { get; } =
    [
        Tenant(
            Rights.ApiDocs,
            false,
            Administrators,
            R,
            null,
            "Server",
            "Read the API documentation",
            "Open the API's documentation and try its routes."
        ),
        Server(
            Rights.ServerSettings,
            W,
            "Change server settings",
            "Change the settings of the whole server and the defaults of every space."
        ),
        Server(
            Rights.ManageTenants,
            W,
            "Manage spaces",
            "Create, change and delete spaces, and manage the accounts and groups of every space."
        ),
        Server(
            Rights.ManageUsers,
            W,
            "Manage all accounts",
            "Create, change and delete any account, put it in any space and make server administrators."
        ),
        Server(
            Rights.ViewStreams,
            R,
            "See video streams",
            "See the videos the server converts while they play, in every space, and who watches them."
        ),
    ];
}
