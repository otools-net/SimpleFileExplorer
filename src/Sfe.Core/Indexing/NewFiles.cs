namespace Otools.Net.Sfe.Core.Indexing;

/// <summary>
/// Files that entered the index together: those a scan found, or those SFE wrote (uploads, copies, extractions,
/// restores) indexed at once. Told to webhooks (agents/docs/features/webhooks.md).
/// </summary>
/// <param name="Count">How many.</param>
/// <param name="Samples">The full paths of the first few (at most <see cref="MaxSamples"/>).</param>
public sealed record NewFiles(int Count, IReadOnlyList<string> Samples)
{
    /// <summary>The most paths kept of a batch.</summary>
    public const int MaxSamples = 10;
}
