using Microsoft.AspNetCore.Mvc;

namespace Otools.Net.Sfe.Api.Endpoints.Activity;

/// <summary>The page of the activity asked for (the query string, bound with <c>[AsParameters]</c>).</summary>
/// <param name="Path">A folder: its lines and those of the folders below it; none or empty for the whole space.</param>
/// <param name="Kinds">Kinds of lines, comma-separated (<c>added,copied</c>); none for every kind.</param>
/// <param name="Before">The <c>next</c> of the page before.</param>
/// <param name="Limit">The most lines of the page.</param>
public sealed record ActivityAsked(
    [FromQuery(Name = "path")] string? Path = null,
    [FromQuery(Name = "kinds")] string? Kinds = null,
    [FromQuery(Name = "before")] string? Before = null,
    [FromQuery(Name = "limit")] int? Limit = null
);
