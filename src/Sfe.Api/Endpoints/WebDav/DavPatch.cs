namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>One property a PROPPATCH sets or removes.</summary>
/// <param name="Name">The property.</param>
/// <param name="Value">Its new value as text (inner XML); null when it is removed.</param>
public sealed record DavPatch(DavName Name, string? Value);
