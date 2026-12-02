using System.Net;
using System.Net.Sockets;

namespace Otools.Net.Sfe.Core.Connections.Outbound;

/// <summary>
/// The one door the server's calls to providers go through: every provider gets its <see cref="HttpClient"/> here,
/// bound to an <see cref="OutboundRule"/>. https only; a host outside the rule is refused before any connection;
/// redirects are never followed by themselves (a provider following one asks again, and is checked again); for
/// addresses typed by people, the address a name resolves to is checked when connecting, so a name pointing at the
/// server's own network is refused too (agents/docs/development/security.md).
/// </summary>
public sealed class OutboundPolicy(Func<HttpMessageHandler>? transport = null)
{
    /// <summary>
    /// How long a connection to a provider may take to open: an unreachable one never holds a request.
    /// </summary>
    public static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// How long a provider may take to start answering. Reading the content it then sends is bounded by the
    /// caller's cancellation, not by this.
    /// </summary>
    public static readonly TimeSpan AnswerTimeout = TimeSpan.FromSeconds(60);

    /// <summary>A client whose every request is checked against <paramref name="rule"/>.</summary>
    public HttpClient CreateClient(OutboundRule rule) =>
        new(new OutboundGuard(rule, transport?.Invoke() ?? Transport(rule)), disposeHandler: true)
        {
            // Downloads last as long as they last: the guard bounds the wait for the answer's headers instead.
            Timeout = Timeout.InfiniteTimeSpan,
        };

    /// <summary>
    /// An address the server may call for a person who typed a host name: not this computer, not its network, nor an
    /// IPv6 address carrying one of those (<see cref="PublicAddresses"/>).
    /// </summary>
    public static bool IsPublic(IPAddress address) => PublicAddresses.Contains(address);

    /// <summary>
    /// Refuses a host typed by a person that <c>Sfe:Connections:AllowedHosts</c> doesn't name (audit B8).
    /// </summary>
    /// <exception cref="RemoteStorageException"><see cref="RemoteErrorKind.Refused"/>.</exception>
    public static void CheckTypedHost(string host, Options.Server.ConnectionOptions options)
    {
        if (!OutboundRule.AllowsTyped(options.AllowedHosts, host))
        {
            throw new RemoteStorageException(
                RemoteErrorKind.Refused,
                $"The server's administrators don't let connections reach {host}."
            );
        }
    }

    /// <summary>
    /// The addresses to try, in order, for a host typed by a person: its public ones, or with
    /// <paramref name="privateAllowed"/> all; <see cref="RemoteErrorKind.Refused"/> when it has none the server may
    /// call, <see cref="RemoteErrorKind.Unavailable"/> when the name is unknown. Protocols other than http (SFTP, FTP)
    /// connect to an address answered, so a name answering differently later gains nothing.
    /// </summary>
    public static async Task<IReadOnlyList<IPAddress>> AddressesOfAsync(
        string host,
        bool privateAllowed,
        CancellationToken cancellationToken
    )
    {
        IPAddress[] addresses;
        try
        {
            addresses = await Dns.GetHostAddressesAsync(host, cancellationToken);
        }
        catch (SocketException error)
        {
            throw new RemoteStorageException(
                RemoteErrorKind.Unavailable,
                "The server's name is unknown.",
                inner: error
            );
        }
        var allowed = addresses.Where(a => privateAllowed || IsPublic(a)).ToList();
        return allowed.Count > 0
            ? allowed
            : throw new RemoteStorageException(
                RemoteErrorKind.Refused,
                "The address is on this computer or its network: the server does not call those."
            );
    }

    private static SocketsHttpHandler Transport(OutboundRule rule)
    {
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            ConnectTimeout = ConnectTimeout,
            PooledConnectionLifetime = TimeSpan.FromMinutes(10),
        };
        if (rule.Hosts.Count == 0 && !rule.PrivateAddresses)
        {
            // A proxy would connect for us, out of sight of the check below.
            handler.UseProxy = false;
            handler.ConnectCallback = ConnectToPublicAddressAsync;
        }
        return handler;
    }

    /// <summary>
    /// Connects to the first public address of the host; the check is on the address connected to, so a name
    /// answering differently a second time (DNS rebinding) gains nothing.
    /// </summary>
    private static async ValueTask<Stream> ConnectToPublicAddressAsync(
        SocketsHttpConnectionContext context,
        CancellationToken cancellationToken
    )
    {
        var address = (await AddressesOfAsync(context.DnsEndPoint.Host, false, cancellationToken))[0];
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(new IPEndPoint(address, context.DnsEndPoint.Port), cancellationToken);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
