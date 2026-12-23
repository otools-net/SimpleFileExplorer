namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// A moment marked in a video (agents/docs/features/video-markers.md): an account's own, or shared with everyone in
/// the space who sees the video. The row goes with the file's index row and follows it through moves.
/// </summary>
public sealed class VideoMarker
{
    /// <summary>The most characters a <see cref="Label"/> may have.</summary>
    public const int MaxLabelLength = 100;

    /// <inheritdoc/>
    public int Id { get; set; }

    /// <summary>The video.</summary>
    public int FileId { get; set; }

    /// <summary>The video.</summary>
    public FileEntry? File { get; set; }

    /// <summary>
    /// The account whose own marker it is (an id of the accounts' database: no foreign key); null for a marker shared
    /// with everyone.
    /// </summary>
    public int? UserId { get; set; }

    /// <summary>Seconds from the start of the video.</summary>
    public double Seconds { get; set; }

    /// <summary>Its name; null shows the time alone.</summary>
    public string? Label { get; set; }

    /// <summary>The account that made it (for a shared one, who may change it besides those with the right).</summary>
    public int? CreatedBy { get; set; }

    /// <summary>When it was made (UTC).</summary>
    public DateTime CreatedAt { get; set; }
}
