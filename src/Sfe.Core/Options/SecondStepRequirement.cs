namespace Otools.Net.Sfe.Core.Options;

/// <summary>Who must have a second step at sign-in (<see cref="SecurityOptions.RequireSecondStep"/>).</summary>
public enum SecondStepRequirement
{
    None,
    Administrators,
    Everyone,
}
