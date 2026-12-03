namespace Otools.Net.Sfe.Core.Access.TwoStep;

/// <summary>A second step being set up: the secret as people type it, and the address of its QR code.</summary>
public sealed record SecondStepSetup(string Secret, string Address);
