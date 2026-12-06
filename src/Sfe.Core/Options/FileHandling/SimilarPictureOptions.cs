namespace Otools.Net.Sfe.Core.Options.FileHandling;

/// <summary>
/// Pictures that look alike: copies at another size, quality or format, or slightly cropped, found from the hashes of
/// their thumbnails (agents/docs/features/similar-pictures.md): pictures without thumbnail are not compared.
/// </summary>
public sealed class SimilarPictureOptions
{
    /// <summary>The default <see cref="MinimumPercent"/>: hashes at most 6 bits of 64 apart.</summary>
    public const int DefaultMinimumPercent = 90;

    /// <summary>
    /// How alike two pictures' hashes must be (the share of their 64 bits that are equal) for them to be listed as
    /// similar. Applies from the next comparison.
    /// </summary>
    public int MinimumPercent { get; set; } = DefaultMinimumPercent;
}
