namespace Otools.Net.Sfe.Api.Endpoints.Viewers;

/// <param name="Path">The movie (<c>.swf</c>), relative to the library root.</param>
public sealed record FlashLinkRequest(string? Path);
