using static Otools.Net.Sfe.Core.Access.RightSets.RightBuilders;

namespace Otools.Net.Sfe.Core.Access.RightSets;

/// <summary>
/// The rights of the server's log and of each group of settings: a part of <see cref="RightCatalog.All"/>, in its
/// order.
/// </summary>
internal static class SettingsRights
{
    public static IReadOnlyList<RightDefinition> All { get; } =
    [
        Tenant(
            Rights.ViewLogs,
            new(Administrators, R),
            new(
                "Logs",
                "Read the logs",
                "Read and search the warnings, errors and messages the server logged for the space (server "
                    + "administrators see those of the whole server)."
            ),
            since: 4
        ),
        Tenant(
            Rights.InterfaceSettings,
            new(Administrators, W),
            new("Settings", "Change interface settings", "Change the space's appearance, browsing and search settings.")
        ),
        Tenant(
            Rights.PlaybackSettings,
            new(Administrators, W),
            new("Settings", "Change playback settings", "Change how the space's video player and external player work.")
        ),
        Tenant(
            Rights.ScanningSettings,
            new(Administrators, W),
            new(
                "Settings",
                "Change scanning settings",
                "Change what scans leave out, the file types they know and what they read in files."
            )
        ),
        Tenant(
            Rights.TagSettings,
            new(Administrators, W),
            new("Settings", "Change tag settings", "Change the tag sidebar and its history.")
        ),
        Tenant(
            Rights.TrackingSettings,
            new(Administrators, W),
            new(
                "Settings",
                "Change duplicates & moves settings",
                "Change how duplicates, moved files and similar videos are found."
            )
        ),
        Tenant(
            Rights.ThumbnailSettings,
            new(Administrators, W),
            new("Settings", "Change thumbnail settings", "Change how thumbnails of pictures and videos are made.")
        ),
        Tenant(
            Rights.TrickplaySettings,
            new(Administrators, W),
            new("Settings", "Change trickplay settings", "Change which videos get trickplay, and how it is made.")
        ),
        Tenant(
            Rights.TaskSettings,
            new(Administrators, W),
            new("Settings", "Change background task settings", "Change how long task logs are kept.")
        ),
        Tenant(
            Rights.EditorSettings,
            new(Administrators, W),
            new(
                "Settings",
                "Change picture editor settings",
                "Change where edited pictures are saved, and their quality."
            ),
            since: 1
        ),
        Tenant(
            Rights.FileSettings,
            new(Administrators, W),
            new(
                "Settings",
                "Change file management settings",
                "Change which names new files and folders may have, and where the work files go."
            ),
            since: 5
        ),
        Tenant(
            Rights.KeepAliveSettings,
            new(Administrators, W),
            new(
                "Settings",
                "Change keep-alive settings",
                "Choose if and how often the library's folder is kept alive on its file server, and see the last pings."
            ),
            since: 11
        ),
        Tenant(
            Rights.LogSettings,
            new(Administrators, W),
            new(
                "Settings",
                "Change log settings",
                "Change how long logs are kept and whether they are also written to files, for the whole server."
            ),
            since: 4
        ),
    ];
}
