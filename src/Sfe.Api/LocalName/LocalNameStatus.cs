namespace Otools.Net.Sfe.Api.LocalName;

/// <summary>
/// What the announcer (<see cref="LocalNameAnnouncer"/>) is doing, for the installation page, the QR code's addresses
/// and the exposure check. One per server; it starts <see cref="LocalNameState.Off"/>.
/// </summary>
public sealed class LocalNameStatus
{
    private volatile Snapshot _now = new(LocalNameState.Off, null);

    /// <summary>The state now.</summary>
    public LocalNameState State => _now.State;

    /// <summary>The host announced or about to be (null while off or not possible).</summary>
    public MdnsHost? Host => _now.Host;

    /// <summary>The address devices open while the name is announced, <c>http://sfe.local:5080</c>; null otherwise.
    /// </summary>
    public string? Origin => _now is { State: LocalNameState.Announced, Host: { } host } ? host.Origin : null;

    /// <summary>Records a new state.</summary>
    public void Set(LocalNameState state, MdnsHost? host) => _now = new Snapshot(state, host ?? _now.Host);

    private sealed record Snapshot(LocalNameState State, MdnsHost? Host);
}
