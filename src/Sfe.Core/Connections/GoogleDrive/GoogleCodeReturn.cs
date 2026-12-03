namespace Otools.Net.Sfe.Core.Connections.GoogleDrive;

/// <summary>What the browser brings back from Google's consent page, with what the server kept for it.</summary>
/// <param name="Code">The code Google gave, to turn into tokens.</param>
/// <param name="ReturnAddress">The address Google sent the browser back to: the same as on the consent page.</param>
/// <param name="Verifier">The PKCE verifier the server kept since the consent page was asked.</param>
internal sealed record GoogleCodeReturn(string Code, string ReturnAddress, string Verifier);
