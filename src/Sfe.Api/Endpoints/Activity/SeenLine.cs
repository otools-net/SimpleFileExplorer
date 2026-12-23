namespace Otools.Net.Sfe.Api.Endpoints.Activity;

/// <summary>
/// A line the reader may see (<see cref="ActivityViews"/>), and the account that did it (for its name).
/// </summary>
internal sealed record SeenLine(int? AccountId, ActivityLine Line);
