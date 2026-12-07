using Microsoft.AspNetCore.Mvc;
using Otools.Net.Sfe.Core.Marking;

namespace Otools.Net.Sfe.Api.Endpoints.Collections;

/// <summary>
/// The page of a collection's files asked for, and what reading it takes besides <see cref="CollectionServices"/>
/// (bound with <c>[AsParameters]</c>: the two query values are in the OpenAPI document, the services not).
/// </summary>
/// <param name="After">The <c>next</c> of the page before; left out for the first page.</param>
/// <param name="Limit">How many files the page gives at most.</param>
/// <param name="Marks">The asker's favourites and playback, attached to the files.</param>
/// <param name="LoggerFactory">Says when those can't be read.</param>
internal sealed record CollectionPageAsk(
    [property: FromQuery(Name = "after")] string? After,
    [property: FromQuery(Name = "limit")] int? Limit,
    AccountMarks Marks,
    ILoggerFactory LoggerFactory
);
