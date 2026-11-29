namespace Otools.Net.Sfe.Core.Connections.FileServers;

/// <summary>
/// A session of a <see cref="FileServerSessionPool"/>, or a place kept for one being opened (no
/// <see cref="Session"/> yet). Changed under the pool's lock only.
/// </summary>
internal sealed class PooledSession(string key)
{
    public string Key { get; } = key;

    public IFileServerSession? Session { get; set; }

    /// <summary>Operations using it now.</summary>
    public int Active { get; set; }

    public DateTimeOffset LastUsed { get; set; }

    /// <summary>An operation failed in a way that leaves it in doubt: closed once no one uses it.</summary>
    public bool Broken { get; set; }

    /// <summary>It may be lent: open, sound, and room for another operation.</summary>
    public bool CanLend(string key, int operationsPerSession) =>
        Key == key && Session is { IsOpen: true } && !Broken && Active < operationsPerSession;

    /// <summary>No one uses it and it shouldn't be lent again.</summary>
    public bool IsSpent => Session is not null && Active == 0 && (Broken || !Session.IsOpen);
}
