using Otools.Net.Sfe.Core.FileTracking;
using Otools.Net.Sfe.Core.Indexing.Music;
using Otools.Net.Sfe.Core.Indexing.PhotoMetadata;
using Otools.Net.Sfe.Core.Indexing.PictureHashes;

namespace Otools.Net.Sfe.Core.Tasks;

/// <summary>
/// The background tasks that read the library's photos and music further than scans do, given together to
/// <see cref="BackgroundTasks"/>.
/// </summary>
/// <param name="PhotoDetails">"Read photo details".</param>
/// <param name="PictureHashes">"Hash pictures".</param>
/// <param name="SimilarPictures">The comparison of the pictures' hashes.</param>
/// <param name="MusicTags">"Read music tags".</param>
public sealed record MediaTasks(
    PhotoDetailsTask PhotoDetails,
    PictureHashTask PictureHashes,
    SimilarPictureFinder SimilarPictures,
    MusicTagsTask MusicTags
);
