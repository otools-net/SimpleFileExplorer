using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Access.RightSets;

/// <summary>
/// The right of webhooks (agents/docs/features/webhooks.md), a part of <see cref="RightCatalog.All"/> kept in its own
/// file: never a guest's, given once to the Administrators group of existing spaces (<see cref="Since"/>).
/// </summary>
internal static class WebhookRights
{
    /// <summary>The catalog revision this right came with.</summary>
    private const int Since = 24;

    public static IReadOnlyList<RightDefinition> All { get; } =
    [
        // Write: it makes the server call addresses outside it, with what happens in the space.
        new(
            Rights.ManageWebhooks,
            RightScope.Tenant,
            false,
            [BuiltInGroup.Administrators],
            "Background tasks",
            "Manage webhooks",
            "Make the server call an address that you give when files are added, a scan ends or a task fails in the "
                + "space. Other programs, such as Home Assistant or n8n, can then act on it.",
            Since,
            RightKind.Write
        ),
    ];
}
