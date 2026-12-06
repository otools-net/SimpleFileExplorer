namespace Otools.Net.Sfe.Core.Pictures.Heif;

/// <summary>One HEVC picture of a HEIF file: its decoder configuration and where its data is in the file.</summary>
/// <param name="Config">The parameter sets and the NAL units' length size.</param>
/// <param name="Location">The item's data, in the file (never in the meta box).</param>
internal sealed record HeifTile(HevcConfig Config, HeifLocation Location);
