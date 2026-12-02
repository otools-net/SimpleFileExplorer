namespace Otools.Net.Sfe.Core.Upgrades;

/// <summary>A version of the changelog.</summary>
/// <param name="Version">The version (<c>x.y.z</c>).</param>
/// <param name="Sections">Its sections (Added, Changed, Fixed…).</param>
public sealed record ChangelogEntry(string Version, IReadOnlyList<ChangelogSection> Sections);
