namespace Otools.Net.Sfe.Core.Connections.FileServers;

/// <summary>Whose sessions a <see cref="FileServerSessionPool"/> lends.</summary>
/// <param name="Account">The server's account (<c>ann@nas.example:22</c>): every session to it counts towards
/// <paramref name="MaxSessions"/>, whichever connection opened it.</param>
/// <param name="Key">The credentials signed in with (a hash of them): a session is lent again only for the same ones,
/// so a connection never uses a session another one signed in to.</param>
/// <param name="MaxSessions">The most sessions open at once to the account.</param>
public sealed record FileServerAccount(string Account, string Key, int MaxSessions);
