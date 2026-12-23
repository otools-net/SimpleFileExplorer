namespace Otools.Net.Sfe.Core.FileTracking;

/// <param name="Count">Pictures in the group; <paramref name="Pictures"/> lists at most
/// <see cref="DuplicateFinder.MaxFilesPerGroup"/>.</param>
/// <param name="WastedBytes">Space taken by all pictures but the biggest.</param>
/// <param name="Pictures">The picture the others are compared to (the most pixels, then the biggest file)
/// first.</param>
public sealed record SimilarPictureGroup(int Count, long WastedBytes, IReadOnlyList<SimilarPicture> Pictures);
