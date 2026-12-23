namespace Otools.Net.Sfe.Core.FileTracking;

/// <param name="Groups">Groups with a picture in the folder asked for.</param>
/// <param name="Files">Pictures in those groups.</param>
/// <param name="WastedBytes">What deleting all but the biggest picture of each group would win back.</param>
/// <param name="Compared">Pictures of the whole library that had a hash and were compared.</param>
/// <param name="Waiting">Pictures not hashed yet when the comparison ran (the "Hash pictures" task hashes
/// them).</param>
/// <param name="MinimumPercent">How alike pictures had to be to be grouped.</param>
public sealed record SimilarPictureSummary(
    int Groups,
    int Files,
    long WastedBytes,
    int Compared,
    int Waiting,
    int MinimumPercent
);
