using System.Linq.Expressions;
using Otools.Net.Sfe.Core.Search;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>An indexed file of the library.</summary>
public sealed class FileEntry : IndexEntry, ISearchableFile<FileEntry>
{
    /// <summary>The highest <see cref="Rating"/>.</summary>
    public const int MaxRating = 5;

    /// <summary>The folder it is in.</summary>
    public int DirectoryId { get; set; }

    /// <summary>The folder it is in.</summary>
    public DirectoryEntry? Directory { get; set; }

    /// <inheritdoc/>
    public long Size { get; set; }

    /// <summary>Extension including the leading dot (e.g. <c>.mp4</c>); empty for a file without one.</summary>
    public string Extension { get; set; } = string.Empty;

    /// <summary>Partial content fingerprint, see <see cref="Indexing.FileFingerprint"/>.</summary>
    public string? Sha1 { get; set; }

    /// <summary>
    /// Pixel width of an image or video, as shown (turned by its orientation metadata); 0 when it could not be read,
    /// null when not read yet (other kinds of files, <see cref="Options.Browsing.ScanOptions.ReadResolution"/> off, no
    /// ffmpeg).
    /// </summary>
    public int? Width { get; set; }

    /// <summary>Pixel height, see <see cref="Width"/>.</summary>
    public int? Height { get; set; }

    /// <summary>
    /// Length of a video or audio file in seconds; 0 when ffmpeg could not tell, null when not read yet (images and
    /// other files, no ffmpeg, or a video or audio file indexed before durations were read: the next scan reads it).
    /// </summary>
    public double? Duration { get; set; }

    /// <summary>
    /// <see cref="Width"/> × <see cref="Height"/>, computed by the database (never written): indexed for the search
    /// sorted by resolution, and filled for every existing row as soon as the column exists.
    /// </summary>
    public long? Pixels { get; private set; }

    /// <summary>
    /// What the last scan of the file found wrong with it (<see cref="Indexing.FileHealthFlags"/>, bits); null when
    /// no scan checked it yet (indexed before 2.1: the next scan does) or its first bytes could not be read.
    /// </summary>
    public int? HealthFlags { get; set; }

    /// <summary>
    /// From 1 to <see cref="MaxRating"/> stars, one rating for everyone in the space; null when nobody rated it
    /// (agents/docs/features/favourites-and-ratings.md).
    /// </summary>
    public int? Rating { get; set; }

    /// <summary>
    /// When a picture or video was taken, as the camera's clock showed it: the local time where it was taken (not
    /// UTC), to the second; null when it doesn't say or its details weren't read (<see cref="DetailsVersion"/>).
    /// </summary>
    public DateTime? TakenAt { get; set; }

    /// <summary>
    /// Minutes east of UTC of <see cref="TakenAt"/> when known (<c>TakenAt - offset</c> is the moment in UTC); null
    /// when the file gives a local time alone.
    /// </summary>
    public short? TakenAtOffset { get; set; }

    /// <summary>
    /// The month and day of <see cref="TakenAt"/> as <c>month × 100 + day</c> (1206 for 6 December), computed by the
    /// database (never written): indexed with <see cref="TakenAt"/>, so "on this day" seeks the pictures of a day of
    /// every year (agents/docs/features/timeline.md). Null when the date taken isn't known.
    /// </summary>
    public int? TakenMonthDay { get; private set; }

    /// <summary>The camera's maker, from the file's metadata.</summary>
    public string? CameraMake { get; set; }

    /// <summary>The camera's model, from the file's metadata.</summary>
    public string? CameraModel { get; set; }

    /// <summary>Degrees north where it was taken (WGS 84); set with <see cref="Longitude"/>.</summary>
    public double? Latitude { get; set; }

    /// <summary>Degrees east where it was taken (WGS 84); set with <see cref="Latitude"/>.</summary>
    public double? Longitude { get; set; }

    /// <summary>The sensitivity (ISO speed) it was taken at.</summary>
    public int? Iso { get; set; }

    /// <summary>
    /// The <see cref="Indexing.PhotoMetadata.PhotoDetailsReader.Version"/> that read the photo details above; null when
    /// not read yet (files indexed before 2.1, a file that couldn't be opened): the "Read photo details" task reads
    /// those (agents/docs/features/photo-details.md).
    /// </summary>
    public int? DetailsVersion { get; set; }

    /// <summary>
    /// The 64-bit difference hash of a picture's thumbnail (<see cref="Indexing.PictureHashes.PictureHash"/>), stored
    /// as its bits; null for other files, a picture not hashed yet (<see cref="PictureHashVersion"/>), or one without a
    /// usable thumbnail (none could be made, or it is flat). Compared by
    /// <see cref="FileTracking.SimilarPictureFinder"/>.
    /// </summary>
    public long? PictureHash { get; set; }

    /// <summary>
    /// The <see cref="Indexing.PictureHashes.PictureHash.Version"/> that hashed the picture; null when not hashed yet
    /// (pictures indexed before 2.1, new or changed ones): the "Hash pictures" task hashes those
    /// (agents/docs/features/similar-pictures.md).
    /// </summary>
    public int? PictureHashVersion { get; set; }

    /// <summary>An audio file's title, from its music tags (agents/docs/features/music-tags.md).</summary>
    public string? TrackTitle { get; set; }

    /// <summary>Who performs an audio file's music, from its tags.</summary>
    public string? Artist { get; set; }

    /// <summary>The artist of the album an audio file is on, from its tags.</summary>
    public string? AlbumArtist { get; set; }

    /// <summary>The album an audio file is on, from its tags.</summary>
    public string? Album { get; set; }

    /// <summary>An audio file's number on its album, from its tags.</summary>
    public int? TrackNumber { get; set; }

    /// <summary>The disc of its album an audio file is on, from its tags.</summary>
    public int? DiscNumber { get; set; }

    /// <summary>The year an audio file's music was released, from its tags.</summary>
    public int? ReleaseYear { get; set; }

    /// <summary>An audio file's genre, from its tags.</summary>
    public string? Genre { get; set; }

    /// <summary>
    /// The <see cref="Indexing.Music.MusicTagsReader.Version"/> that read the music tags above; null when not read
    /// yet (audio files indexed before 2.1, a file that couldn't be opened): the "Read music tags" task reads those.
    /// </summary>
    public int? MusicTagsVersion { get; set; }

    /// <summary>Its tags.</summary>
    public List<FileTag> TagLinks { get; set; } = [];

    /// <summary>The accounts that count it among their favourites.</summary>
    public List<FileMark> Marks { get; set; } = [];

    /// <summary>How far each account played it (agents/docs/features/watched-and-resume.md).</summary>
    public List<PlaybackState> PlaybackStates { get; set; } = [];

    /// <summary>The collections it is in (agents/docs/features/collections.md).</summary>
    public List<CollectionItem> CollectionItems { get; set; } = [];

    /// <summary>Its description (agents/docs/features/descriptions.md); null when it has none.</summary>
    public FileNote? Note { get; set; }

    /// <inheritdoc/>
    public static Expression<Func<FileEntry, int?>> SortRating { get; } = f => f.Rating;

    /// <inheritdoc/>
    public static Expression<Func<FileEntry, bool>> IsRated { get; } = f => f.Rating != null;

    /// <inheritdoc/>
    public static Expression<Func<FileEntry, bool>> RatedAs(SizeComparison comparison, int stars) =>
        comparison switch
        {
            SizeComparison.LessThan => f => f.Rating != null && f.Rating < stars,
            SizeComparison.LessThanOrEqual => f => f.Rating != null && f.Rating <= stars,
            SizeComparison.GreaterThan => f => f.Rating > stars,
            SizeComparison.GreaterThanOrEqual => f => f.Rating >= stars,
            _ => f => f.Rating == stars,
        };

    /// <summary>The search sorts by the name itself (the library's collation).</summary>
    public static Expression<Func<FileEntry, string?>> SortName { get; } = f => f.Name;

    /// <inheritdoc/>
    public static bool SortNameMayBeMissing => false;

    /// <inheritdoc/>
    public static Expression<Func<FileEntry, bool>> IsTagged { get; } = f => f.TagLinks.Any();

    /// <inheritdoc/>
    public static Expression<Func<FileEntry, bool>> HasAnyTag(int[] ids) =>
        f => f.TagLinks.Any(l => ids.Contains(l.TagId));

    /// <inheritdoc/>
    /// <remarks><c>f.Marks.Any(mark)</c>, built by hand: the compiler can't put an expression into a lambda.</remarks>
    public static Expression<Func<FileEntry, bool>> HasMark(Expression<Func<FileMark, bool>> mark)
    {
        var file = Expression.Parameter(typeof(FileEntry), "f");
        var marks = Expression.Property(file, nameof(Marks));
        var any = Expression.Call(typeof(Enumerable), nameof(Enumerable.Any), [typeof(FileMark)], marks, mark);
        return Expression.Lambda<Func<FileEntry, bool>>(any, file);
    }

    /// <inheritdoc/>
    /// <remarks><c>f.PlaybackStates.Any(state)</c>, built by hand as <see cref="HasMark"/>.</remarks>
    public static Expression<Func<FileEntry, bool>> HasPlayback(Expression<Func<PlaybackState, bool>> state)
    {
        var file = Expression.Parameter(typeof(FileEntry), "f");
        var states = Expression.Property(file, nameof(PlaybackStates));
        var any = Expression.Call(typeof(Enumerable), nameof(Enumerable.Any), [typeof(PlaybackState)], states, state);
        return Expression.Lambda<Func<FileEntry, bool>>(any, file);
    }

    /// <inheritdoc/>
    public static Expression<Func<FileEntry, bool>> HasHealthFlag(int flag) =>
        f => f.HealthFlags != null && (f.HealthFlags.Value & flag) != 0;

    /// <inheritdoc/>
    public static Expression<Func<FileEntry, DateTime?>> SortTakenAt { get; } = f => f.TakenAt;

    /// <inheritdoc/>
    public static Expression<Func<FileEntry, bool>> PhotoDetail(PhotoFilter filter) => SearchPhotoTerms.Of(filter);

    /// <inheritdoc/>
    public static Expression<Func<FileEntry, string?>> SortArtist { get; } = f => f.Artist;

    /// <inheritdoc/>
    public static Expression<Func<FileEntry, bool>> MusicTag(MusicFilter filter) => SearchMusicTerms.Of(filter);

    /// <inheritdoc/>
    public static Expression<Func<FileEntry, bool>> Described(NoteFilter filter) => SearchNoteTerms.Of(filter);
}
