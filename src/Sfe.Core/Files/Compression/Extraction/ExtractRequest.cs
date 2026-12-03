namespace Otools.Net.Sfe.Core.Files.Compression.Extraction;

/// <summary>What <see cref="ArchiveExtractor.Extract"/> extracts, where, and who is told as it goes.</summary>
/// <param name="Archive">The archive's file.</param>
/// <param name="Format">Its format, as found by its bytes.</param>
/// <param name="Password">Its password, when it has one.</param>
/// <param name="Into">The folder written into (which exists).</param>
/// <param name="Chosen">
/// Paths inside the archive (segments joined by <c>/</c>, as the catalog gives them) to extract with what is below
/// them, each written from its own name (a chosen <c>a/b</c> is written as <c>b</c>); null: everything.
/// </param>
/// <param name="Limits">What is left out, and when the extraction stops.</param>
public sealed record ExtractRequest(
    string Archive,
    ArchiveFormat Format,
    string? Password,
    string Into,
    IReadOnlyCollection<string>? Chosen,
    ExtractLimits Limits
)
{
    /// <summary>Told each file's declared size before it is written: throws when the disk can't take it.</summary>
    public Action<long>? Reserve { get; init; }

    /// <summary>How far into the archive's file the pass is.</summary>
    public Action<long>? Read { get; init; }

    /// <summary>Bytes written, as they are.</summary>
    public Action<long>? Written { get; init; }
}
