namespace Otools.Net.Sfe.Core.Data;

/// <summary>Why a public share ended (stored by name).</summary>
public enum PublicShareEndReason
{
    /// <summary>Its owner or an administrator ended it.</summary>
    Revoked,

    /// <summary>What it shared was deleted or moved to the trash through SFE.</summary>
    Deleted,

    /// <summary>
    /// What it shared was found gone (deleted outside SFE): a later file of that name is never served.
    /// </summary>
    Missing,
}
