using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Access.RightSets;

/// <summary>
/// Who has a space's right by default and what it lets them do: a part of a <see cref="RightDefinition"/>.
/// </summary>
/// <param name="Defaults">The built-in groups given the right in a new space.</param>
/// <param name="Kind">Whether the right only reads or also changes something.</param>
/// <param name="AtFolder">The access a folder rule must allow for the right to apply there; null when the right is
/// not about folders.</param>
/// <param name="GuestAllowed">Whether the right may be given to guests.</param>
internal sealed record RightGrant(
    BuiltInGroup[] Defaults,
    RightKind Kind,
    FolderLevel? AtFolder = null,
    bool GuestAllowed = false
);
