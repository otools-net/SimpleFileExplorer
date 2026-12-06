namespace Otools.Net.Sfe.Core.Options.FileHandling;

/// <summary>Duplicate files and files moved, renamed or deleted since they were indexed.</summary>
public sealed class FileTrackingOptions
{
    /// <inheritdoc cref="DuplicateOptions"/>
    public DuplicateOptions Duplicates { get; set; } = new();

    /// <inheritdoc cref="RelinkOptions"/>
    public RelinkOptions Relink { get; set; } = new();

    /// <inheritdoc cref="SimilarVideoOptions"/>
    public SimilarVideoOptions SimilarVideos { get; set; } = new();

    /// <inheritdoc cref="SimilarPictureOptions"/>
    public SimilarPictureOptions SimilarPictures { get; set; } = new();
}
