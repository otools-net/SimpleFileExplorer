namespace Otools.Net.Sfe.Core.Indexing.Music;

/// <summary>Where the "Read music tags" task stands (<see cref="MusicTagsTask"/>).</summary>
/// <param name="Running">A run is going on.</param>
/// <param name="Read">Files the run going on (or the last one) has read.</param>
/// <param name="Total">Files that were due when it started.</param>
/// <param name="Started">When it started; null before any run.</param>
public sealed record MusicTagsStatus(bool Running, int Read, int Total, DateTimeOffset? Started);
