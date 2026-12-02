namespace Otools.Net.Sfe.Core.Files.Compression.Extraction;

/// <summary>An entry not extracted, and why.</summary>
public sealed record ExtractLeftOut(string Name, string Reason);
