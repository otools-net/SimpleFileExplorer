using static Otools.Net.Sfe.Core.Access.RightBuilders;

namespace Otools.Net.Sfe.Core.Access;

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
            false,
            Administrators,
            R,
            null,
            "Logs",
            "Read the logs",
            "Read and search the warnings, errors and messages the server logged for the space (server administrators "
                + "see those of the whole server).",
            since: 4
        ),
        Tenant(
            Rights.InterfaceSettings,
            false,
            Administrators,
            W,
            null,
            "Settings",
            "Change interface settings",
            "Change the space's appearance, browsing and search settings."
        ),
        Tenant(
            Rights.PlaybackSettings,
            false,
            Administrators,
            W,
            null,
            "Settings",
            "Change playback settings",
            "Change how the space's video player and external player work."
        ),
        Tenant(
            Rights.ScanningSettings,
            false,
            Administrators,
            W,
            null,
            "Settings",
            "Change scanning settings",
            "Change what scans leave out, the file types they know and what they read in files."
        ),
        Tenant(
            Rights.TagSettings,
            false,
            Administrators,
            W,
            null,
            "Settings",
            "Change tag settings",
            "Change the tag sidebar and its history."
        ),
        Tenant(
            Rights.TrackingSettings,
            false,
            Administrators,
            W,
            null,
            "Settings",
            "Change duplicates & moves settings",
            "Change how duplicates, moved files and similar videos are found."
        ),
        Tenant(
            Rights.ThumbnailSettings,
            false,
            Administrators,
            W,
            null,
            "Settings",
            "Change thumbnail settings",
            "Change how thumbnails of pictures and videos are made."
        ),
        Tenant(
            Rights.TrickplaySettings,
            false,
            Administrators,
            W,
            null,
            "Settings",
            "Change trickplay settings",
            "Change which videos get trickplay, and how it is made."
        ),
        Tenant(
            Rights.TaskSettings,
            false,
            Administrators,
            W,
            null,
            "Settings",
            "Change background task settings",
            "Change how long task logs are kept."
        ),
        Tenant(
            Rights.EditorSettings,
            false,
            Administrators,
            W,
            null,
            "Settings",
            "Change picture editor settings",
            "Change where edited pictures are saved, and their quality.",
            since: 1
        ),
        Tenant(
            Rights.FileSettings,
            false,
            Administrators,
            W,
            null,
            "Settings",
            "Change file management settings",
            "Change which names new files and folders may have, and where the work files go.",
            since: 5
        ),
        Tenant(
            Rights.KeepAliveSettings,
            false,
            Administrators,
            W,
            null,
            "Settings",
            "Change keep-alive settings",
            "Choose if and how often the library's folder is kept alive on its file server, and see the last pings.",
            since: 11
        ),
        Tenant(
            Rights.LogSettings,
            false,
            Administrators,
            W,
            null,
            "Settings",
            "Change log settings",
            "Change how long logs are kept and whether they are also written to files, for the whole server.",
            since: 4
        ),
    ];
}
