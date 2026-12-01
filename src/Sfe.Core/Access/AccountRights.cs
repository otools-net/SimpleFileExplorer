using static Otools.Net.Sfe.Core.Access.RightBuilders;

namespace Otools.Net.Sfe.Core.Access;

/// <summary>
/// The rights of managing members and of each account's own things: a part of <see cref="RightCatalog.All"/>, in its
/// order.
/// </summary>
internal static class AccountRights
{
    public static IReadOnlyList<RightDefinition> All { get; } =
    [
        Tenant(
            Rights.ManageMembers,
            false,
            Administrators,
            W,
            null,
            "Access",
            "Manage the space's accounts and groups",
            "Create accounts in the space, put them in its groups, choose what each group may do and open the "
                + "space to visitors."
        ),
        Tenant(
            Rights.OwnPreferences,
            false,
            Members,
            W,
            null,
            "Account",
            "Keep your own settings",
            "Keep your own theme, page sizes and player settings on the server."
        ),
        Tenant(
            Rights.OwnPassword,
            false,
            Members,
            W,
            null,
            "Account",
            "Change your password",
            "Change the password of your local account."
        ),
        Tenant(
            Rights.OwnSessions,
            false,
            Members,
            W,
            null,
            "Account",
            "Sign out everywhere",
            "End every other session of your account at once: its browsers and devices sign in again, the links it "
                + "gave to external players stop. Access tokens stay.",
            since: 18
        ),
        Tenant(
            Rights.QuickLinks,
            false,
            Members,
            W,
            Readable,
            "Account",
            "Keep quick links",
            "Keep folders and files at hand in the sidebar's quick links.",
            since: 3
        ),
        Tenant(
            Rights.HomeFolder,
            false,
            Members,
            W,
            Readable,
            "Account",
            "Use a home folder",
            "Go to your home folder from the sidebar, and choose which folder it is.",
            since: 15
        ),
        Tenant(
            Rights.RecentFiles,
            false,
            Members,
            W,
            Readable,
            "Account",
            "Keep recent files",
            "See the files you opened lately on the dashboard; SFE remembers the last 50.",
            since: 16
        ),
    ];
}
