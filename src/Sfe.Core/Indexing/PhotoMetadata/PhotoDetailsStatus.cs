namespace Otools.Net.Sfe.Core.Indexing.PhotoMetadata;

/// <summary>Where the "Read photo details" task stands (<see cref="PhotoDetailsTask"/>).</summary>
/// <param name="Running">A run is going on.</param>
/// <param name="Read">Files the run going on (or the last one) has read.</param>
/// <param name="Total">Files that were due when it started.</param>
/// <param name="Started">When it started; null before any run.</param>
public sealed record PhotoDetailsStatus(bool Running, int Read, int Total, DateTimeOffset? Started);
