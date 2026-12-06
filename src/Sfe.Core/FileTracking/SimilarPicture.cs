using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Core.FileTracking;

/// <param name="File">The picture.</param>
/// <param name="Match">How alike its hash and the first picture's of the group are, in percent of their 64 bits; null
/// for that first picture.</param>
/// <param name="Width">Its width in pixels, when the index knows it.</param>
/// <param name="Height">Its height in pixels, when the index knows it.</param>
public sealed record SimilarPicture(LibraryItem File, int? Match, int? Width, int? Height);
