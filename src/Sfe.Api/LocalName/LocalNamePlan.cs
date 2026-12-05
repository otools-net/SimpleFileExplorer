namespace Otools.Net.Sfe.Api.LocalName;

/// <summary>What <see cref="LocalNameGate"/> decided at start.</summary>
/// <param name="State"><see cref="LocalNameState.Starting"/> when the name is to be announced, otherwise why not.
/// </param>
/// <param name="Host">What to announce; null when nothing is.</param>
public sealed record LocalNamePlan(LocalNameState State, MdnsHost? Host);
