using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Activity;

/// <summary>A page of the activity asked for (<see cref="ActivityStore.PageAsync"/>).</summary>
/// <param name="Folder">The full path of a folder: its lines and those of the folders below it; null for all.</param>
/// <param name="Kinds">Only lines of these kinds; null or empty for every kind.</param>
/// <param name="Before">Lines older than this; null from the newest.</param>
/// <param name="Take">How many lines the page holds at most.</param>
public sealed record ActivityQuery(
    string? Folder,
    IReadOnlyCollection<ActivityKind>? Kinds,
    ActivityCursor? Before,
    int Take
);
