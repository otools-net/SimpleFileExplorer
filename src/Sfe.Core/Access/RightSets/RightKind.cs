namespace Otools.Net.Sfe.Core.Access.RightSets;

/// <summary>
/// What a right does: only looks (<see cref="Read"/>), or changes something through one of its routes.
/// </summary>
public enum RightKind
{
    /// <summary>Only looks.</summary>
    Read,

    /// <summary>Changes something.</summary>
    Write,
}
