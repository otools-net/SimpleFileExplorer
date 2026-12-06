using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Indexing.PhotoMetadata;

namespace Otools.Net.Sfe.Core.Indexing;

/// <summary>The photo details of the files a scan writes (agents/docs/features/photo-details.md).</summary>
public sealed partial class DirectoryIndexer
{
    /// <summary>The file is a picture or a video, whose metadata may hold photo details.</summary>
    private bool ReadsDetails(FileInfo file) => PhotoDetailsReader.Reads(classifier.Classify(file.Extension));

    /// <summary>
    /// Reads the file's photo details into its entry. A file entering the index (<paramref name="isNew"/>) also takes
    /// the rating written in it: nobody can have rated it in SFE yet. Never over a rating SFE has.
    /// </summary>
    private void CopyDetails(FileInfo file, FileEntry entry, bool isNew)
    {
        var details = dimensions.Details.Read(file.FullName);
        PhotoDetailsColumns.Write(entry, details);
        if (isNew && entry.Rating is null)
            entry.Rating = details?.Rating;
    }
}
