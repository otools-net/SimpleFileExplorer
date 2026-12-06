using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Indexing.Music;
using Otools.Net.Sfe.Core.Indexing.PhotoMetadata;

namespace Otools.Net.Sfe.Core.Indexing;

/// <summary>The photo details of the files a scan writes (agents/docs/features/photo-details.md).</summary>
public sealed partial class DirectoryIndexer
{
    /// <summary>
    /// Reads the photo details of a picture or video, or the music tags of an audio file, when the file is new or
    /// changed (<paramref name="changed"/>), or its row lacks those of the current reader. A row attached with its
    /// stored values gets every column of them written, so that a value the file lost is emptied.
    /// </summary>
    private void ReadMetadata(SfeDbContext db, FileInfo file, FileEntry entry, IndexedFile? known, bool changed)
    {
        if (ReadsDetails(file) && (changed || PhotoDetailsColumns.AreDue(known!.DetailsVersion)))
        {
            CopyDetails(file, entry, isNew: known is null);
            if (known is not null)
                PhotoDetailsColumns.MarkWritten(db.Entry(entry));
        }
        else if (ReadsMusicTags(file) && (changed || MusicTagsColumns.AreDue(known!.MusicTagsVersion)))
        {
            CopyMusicTags(file, entry);
            if (known is not null)
                MusicTagsColumns.MarkWritten(db.Entry(entry));
        }
    }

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
