namespace Otools.Net.Sfe.Core.Options.Server;

/// <summary>
/// Connections to storage outside the library (<c>Sfe:Connections</c>): whoever runs the server decides whether
/// they exist at all, of which kinds and at which levels. The server calls the providers' addresses itself, so
/// these are locked from the environment (<c>Sfe:Locked</c>: <c>connections.*</c>) on a server that must not.
/// </summary>
public sealed class ConnectionOptions
{
    /// <summary>The level of a connection private to its owner (<see cref="Levels"/>).</summary>
    public const string AccountLevel = "account";

    /// <summary>The level of a connection a library's members use (<see cref="Levels"/>).</summary>
    public const string LibraryLevel = "library";

    /// <summary>The level of a connection offered to the libraries (<see cref="Levels"/>).</summary>
    public const string ServerLevel = "server";

    /// <summary>
    /// The values of the providers' apps (<see cref="Connections.SignIns.ProviderApps"/>), by kind then field id, both
    /// ignoring case. Not a property: the configuration binder would read them from a section of its own.
    /// </summary>
    private Dictionary<string, Dictionary<string, string>> _apps = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Off: no connection is listed, opened or made, whatever the rights say.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>The kinds allowed (<c>dropbox</c>); empty = every kind the server knows.</summary>
    public List<string> Providers { get; set; } = [];

    /// <summary>
    /// The levels a connection may be made at: <c>account</c> (private to its owner), <c>library</c> (a library's
    /// members), <c>server</c> (offered to libraries). Connections of a level taken out stay but are not usable.
    /// </summary>
    public List<string> Levels { get; set; } = [AccountLevel, LibraryLevel, ServerLevel];

    /// <summary>
    /// A provider whose address is typed by a person may be on this computer or its network (loopback, private and
    /// link-local addresses). Only in the configuration: on a server open to others it lets them reach what the
    /// network hides. A Local server allows it without this.
    /// </summary>
    public bool AllowPrivateAddresses { get; set; }

    /// <summary>
    /// The hosts an address typed by a person (WebDAV, Nextcloud, SFTP, FTP) may name: names (<c>dav.example.com</c>)
    /// or every name under one (<c>*.example.com</c>); empty for any (audit B8). Only in the configuration: it decides
    /// whom the server may be made to contact.
    /// </summary>
    public List<string> AllowedHosts { get; set; } = [];

    /// <summary>
    /// The most sessions open at once to one account of a file server (SFTP; FTP), whatever the number of connections
    /// using it: servers limit them. Kept open a while and reused (FileServerSessionPool). Only in the configuration.
    /// </summary>
    public int SessionsPerServer { get; set; } = DefaultSessionsPerServer;

    /// <summary><see cref="SessionsPerServer"/> when the configuration doesn't say.</summary>
    public const int DefaultSessionsPerServer = 4;

    /// <inheritdoc cref="ConnectionCacheOptions"/>
    public ConnectionCacheOptions Cache { get; set; } = new();

    /// <summary>
    /// A value of a provider's app (<c>Sfe:Connections:Dropbox:AppKey</c>, or the setting
    /// <c>connections.dropbox.appKey</c>), trimmed; null when empty or not set.
    /// </summary>
    public string? AppValue(string kind, string id) =>
        _apps.TryGetValue(kind, out var values) && values.TryGetValue(id, out var value) ? value : null;

    /// <summary>
    /// A copy with <paramref name="values"/> as the app of <paramref name="kind"/>'s (a draft checked as if saved):
    /// these options may be shared, never changed.
    /// </summary>
    public ConnectionOptions WithApp(string kind, IReadOnlyDictionary<string, string> values)
    {
        var copy = (ConnectionOptions)MemberwiseClone();
        copy._apps = new(StringComparer.OrdinalIgnoreCase);
        foreach (var (app, set) in _apps)
            copy._apps[app] = new(set, StringComparer.OrdinalIgnoreCase);
        foreach (var (id, value) in values)
            copy.SetAppValue(kind, id, value);
        return copy;
    }

    /// <summary>Sets a value of <see cref="AppValue"/>; empty or null removes it.</summary>
    public void SetAppValue(string kind, string id, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            if (_apps.TryGetValue(kind, out var set))
                set.Remove(id);
            return;
        }
        if (!_apps.TryGetValue(kind, out var values))
            _apps[kind] = values = new(StringComparer.OrdinalIgnoreCase);
        values[id] = value.Trim();
    }
}
