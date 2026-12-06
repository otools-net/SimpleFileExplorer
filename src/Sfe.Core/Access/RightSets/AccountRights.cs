using static Otools.Net.Sfe.Core.Access.RightSets.RightBuilders;

namespace Otools.Net.Sfe.Core.Access.RightSets;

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
            new(Administrators, W),
            new(
                "Access",
                "Manage the space's accounts and groups",
                "Create accounts in the space, put them in its groups, choose what each group may do and open the "
                    + "space to visitors."
            )
        ),
        Tenant(
            Rights.OwnPreferences,
            new(Members, W),
            new(
                "Account",
                "Keep your own settings",
                "Keep your own theme, page sizes and player settings on the server."
            )
        ),
        Tenant(
            Rights.OwnPassword,
            new(Members, W),
            new("Account", "Change your password", "Change the password of your local account.")
        ),
        Tenant(
            Rights.OwnSessions,
            new(Members, W),
            new(
                "Account",
                "Sign out everywhere",
                "End every other session of your account at once: its browsers and devices sign in again, the links it "
                    + "gave to external players stop. Access tokens stay."
            ),
            since: 18
        ),
        Tenant(
            Rights.QuickLinks,
            new(Members, W, Readable),
            new("Account", "Keep quick links", "Keep folders and files at hand in the sidebar's quick links."),
            since: 3
        ),
        Tenant(
            Rights.HomeFolder,
            new(Members, W, Readable),
            new(
                "Account",
                "Use a home folder",
                "Go to your home folder from the sidebar, and choose which folder it is."
            ),
            since: 15
        ),
        Tenant(
            Rights.FolderOrder,
            new(Members, W, Readable),
            new(
                "Account",
                "Keep an order per folder",
                "Keep a folder listed in an order of its own, for example by date, whatever order the other folders "
                    + "are listed in."
            ),
            since: 19
        ),
        Tenant(
            Rights.RecentFiles,
            new(Members, W, Readable),
            new(
                "Account",
                "Keep recent files",
                "See the files you opened lately on the dashboard; SFE remembers the last 50."
            ),
            since: 16
        ),
        Tenant(
            Rights.Favourites,
            new(Members, W, Readable),
            new(
                "Account",
                "Keep favourites",
                "Add files to your favourites and find them again with a search. Each account has its own favourites."
            ),
            since: 20
        ),
        // Not for guests: a visitor has no account to keep it for, and a guest account is often shared.
        Tenant(
            Rights.Playback,
            new(Members, W, Readable),
            new(
                "Account",
                "Remember what you watched and read",
                "Go on from where you stopped in a video, an audio file, a PDF or a book, and see which ones you "
                    + "finished. Each account has its own."
            ),
            since: 23
        ),
    ];
}
