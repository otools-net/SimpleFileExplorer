using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files;

namespace Otools.Net.Sfe.Core.Activity;

/// <summary>
/// Something done to items of one folder, queued by <see cref="ActivityRecorder"/> for <see cref="ActivityWriter"/>.
/// </summary>
/// <param name="Kind">What was done.</param>
/// <param name="Actor">Who did it; null for a scan.</param>
/// <param name="Folder">The full path of the folder the items are in (were in, for a delete).</param>
/// <param name="Folders">The items are folders.</param>
/// <param name="Count">How many items.</param>
/// <param name="Names">The names of the first few.</param>
public sealed record ActivityNews(
    ActivityKind Kind,
    FileActor? Actor,
    string Folder,
    bool Folders,
    int Count,
    IReadOnlyList<string> Names
)
{
    /// <summary>The full path of the folder they came from (moves and copies).</summary>
    public string? From { get; init; }

    /// <summary>The tag given, or the old name of a renamed item.</summary>
    public string? Detail { get; init; }

    /// <summary>When (UTC); set by <see cref="ActivityRecorder"/>.</summary>
    public DateTime At { get; init; }
}
