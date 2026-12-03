namespace Otools.Net.Sfe.Core.Files.Jobs;

/// <param name="Level">Deflate level of the files (0: stored).</param>
/// <param name="SkipCompressed">Files already compressed (pictures, videos, archives…) stored whatever the
/// level.</param>
/// <param name="Exclude">The real path of the zip being written: never put into itself.</param>
/// <param name="Read">Told the bytes read, as they are read.</param>
/// <param name="Written">Told the zip's length after each file.</param>
public sealed record CompressOptions(
    int Level = 6,
    bool SkipCompressed = true,
    string? Exclude = null,
    Action<int>? Read = null,
    Action<long>? Written = null
);
