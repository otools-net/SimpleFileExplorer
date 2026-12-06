namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>One list of an <c>If</c> header: conditions that must all hold, of one resource.</summary>
/// <param name="Resource">The address it is about (a tagged list); null: the request's own address.</param>
/// <param name="Conditions">Its conditions.</param>
public sealed record DavIfList(string? Resource, IReadOnlyList<DavIfCondition> Conditions);
