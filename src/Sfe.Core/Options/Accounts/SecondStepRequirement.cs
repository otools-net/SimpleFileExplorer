namespace Otools.Net.Sfe.Core.Options.Accounts;

/// <summary>Who must have a second step at sign-in (<see cref="SecurityOptions.RequireSecondStep"/>).</summary>
public enum SecondStepRequirement
{
    /// <summary>Nobody (the default): each account chooses.</summary>
    None,

    /// <summary>Server administrators and the members of a space's Administrators.</summary>
    Administrators,

    /// <summary>Everyone with a local account.</summary>
    Everyone,
}
