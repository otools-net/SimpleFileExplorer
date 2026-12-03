using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Access.RightSets;

/// <summary>
/// The rights of background tasks, a part of <see cref="RightCatalog.All"/> kept in its own file: space-wide, never a
/// guest's, the Administrators' by default. They build their definitions without <see cref="RightCatalog"/>, which
/// reads this list while it initializes.
/// </summary>
internal static class TaskRights
{
    private const string Area = "Background tasks";

    public static IReadOnlyList<RightDefinition> All { get; } =
    [
        Space(
            Rights.ViewTasks,
            RightKind.Read,
            "See background tasks",
            "See what is running, when tasks run next, and their history and logs."
        ),
        Space(Rights.RunTasks, RightKind.Write, "Run background tasks", "Start and cancel background tasks."),
        Space(
            Rights.ScheduleTasks,
            RightKind.Write,
            "Schedule background tasks",
            "Create, change and delete schedules, and clear the task history."
        ),
        Space(
            Rights.ManageSync,
            RightKind.Write,
            "Manage sync jobs",
            "Save, change, delete and run sync jobs, which copy a folder's changes to another place (the library or "
                + "a connection) with the rights of the account running them.",
            since: 17
        ),
    ];

    private static RightDefinition Space(string id, RightKind kind, string title, string description, int since = 0) =>
        new(id, RightScope.Tenant, false, [BuiltInGroup.Administrators], Area, title, description, since, kind);
}
