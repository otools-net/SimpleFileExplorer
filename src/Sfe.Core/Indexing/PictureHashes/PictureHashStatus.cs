namespace Otools.Net.Sfe.Core.Indexing.PictureHashes;

/// <summary>Where the "Hash pictures" task stands (<see cref="PictureHashTask"/>).</summary>
/// <param name="Running">A run is going on.</param>
/// <param name="Hashed">Pictures the run going on (or the last one) has hashed.</param>
/// <param name="Total">Pictures that were due when it started.</param>
/// <param name="Started">When it started; null before any run.</param>
public sealed record PictureHashStatus(bool Running, int Hashed, int Total, DateTimeOffset? Started);
