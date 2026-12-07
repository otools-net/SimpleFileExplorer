using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Api.Endpoints.Activity;

/// <summary>A line of the activity as the reader may see it.</summary>
/// <param name="Id">Its number.</param>
/// <param name="Kind">What was done.</param>
/// <param name="Path">The folder the items are in (were in, for a delete), in the library; empty for its top.</param>
/// <param name="From">The folder they came from (moves and copies); null otherwise or when the reader can't see it.
/// </param>
/// <param name="Actor">Who did it: an account, someone without one, or nobody (a scan found the files).</param>
/// <param name="Name">The account's name today; null when it was deleted, or for others.</param>
/// <param name="Mine">The reader did it.</param>
/// <param name="Count">How many items (those the reader may see, when folders are hidden from them).</param>
/// <param name="Folders">The items are folders.</param>
/// <param name="Names">The names of the first few the reader may see.</param>
/// <param name="Detail">The tag given; the old name of the one item renamed; null otherwise.</param>
/// <param name="At">When it last happened.</param>
public sealed record ActivityLine(
    long Id,
    ActivityKind Kind,
    string Path,
    string? From,
    ActivityActor Actor,
    string? Name,
    bool Mine,
    int Count,
    bool Folders,
    IReadOnlyList<string> Names,
    string? Detail,
    DateTimeOffset At
);

/// <summary>A page of the activity.</summary>
/// <param name="Items">Its lines, newest first.</param>
/// <param name="Next">Pass it as <c>before</c> for the next page; null at the end.</param>
public sealed record ActivityList(IReadOnlyList<ActivityLine> Items, string? Next);
