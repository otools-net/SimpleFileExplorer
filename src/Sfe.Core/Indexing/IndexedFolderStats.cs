namespace Otools.Net.Sfe.Core.Indexing;

/// <summary>What the index holds of a folder, before removing it from the index.</summary>
/// <param name="Indexed">The folder itself is in the index.</param>
/// <param name="Directories">The folder and its sub-folders in the index.</param>
/// <param name="Files">The files in them.</param>
/// <param name="TaggedFiles">Of <paramref name="Files"/>, those with tags.</param>
/// <param name="KeptFiles">Of <paramref name="Files"/>, those kept as missing files when they leave the index: with
/// tags, a rating, favourites, collections or a description (<see cref="FileTracking.MissingFileRecorder"/>).</param>
public sealed record IndexedFolderStats(bool Indexed, int Directories, int Files, int TaggedFiles, int KeptFiles);
