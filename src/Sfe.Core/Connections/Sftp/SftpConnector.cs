using System.Net;
using System.Net.Sockets;
using System.Text;
using Otools.Net.Sfe.Core.Connections.FileServers;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Options.Server;
using Renci.SshNet;
using Renci.SshNet.Common;

namespace Otools.Net.Sfe.Core.Connections.Sftp;

/// <summary>
/// Opens SFTP sessions with SSH.NET. The host is resolved by SFE and checked as for every address typed by a person
/// (<see cref="OutboundPolicy.AddressesOfAsync"/>: this computer and its network only with
/// <see cref="ConnectionOptions.AllowPrivateAddresses"/>), then SSH.NET connects to that address; the server's key is
/// compared with the one accepted before the name and password or key are sent. Timeouts are
/// <see cref="OutboundPolicy"/>'s.
/// </summary>
public sealed class SftpConnector : ISftpConnector
{
    /// <summary>How often an open session tells the server it is there.</summary>
    public static readonly TimeSpan KeepAlive = TimeSpan.FromSeconds(30);

    /// <inheritdoc/>
    public async Task<IFileServerSession> ConnectAsync(
        SftpCredentials credentials,
        ConnectionOptions options,
        CancellationToken cancellationToken
    )
    {
        OutboundPolicy.CheckTypedHost(credentials.Host, options);
        var addresses = await OutboundPolicy.AddressesOfAsync(
            credentials.Host,
            options.AllowPrivateAddresses,
            cancellationToken
        );
        for (var next = 0; ; next++)
        {
            try
            {
                return await ConnectToAsync(addresses[next], credentials, cancellationToken);
            }
            catch (RemoteStorageException error) when (Unreached(error) && next + 1 < addresses.Count)
            {
                // A name with an address that doesn't answer (IPv6 without a route): the next one.
            }
        }
    }

    /// <summary>A session at one of the host's addresses.</summary>
    private static async Task<IFileServerSession> ConnectToAsync(
        IPAddress address,
        SftpCredentials credentials,
        CancellationToken cancellationToken
    )
    {
        var info = new Renci.SshNet.ConnectionInfo(
            address.ToString(),
            credentials.Port,
            credentials.Name,
            SignIns(credentials)
        )
        {
            Timeout = OutboundPolicy.ConnectTimeout,
        };
        var client = new SftpClient(info)
        {
            OperationTimeout = OutboundPolicy.AnswerTimeout,
            // Sessions wait in the pool: a connection dropped meanwhile (a router forgetting it) is seen closed.
            KeepAliveInterval = KeepAlive,
        };
        string? refusedKey = null;
        client.HostKeyReceived += (_, key) =>
        {
            key.CanTrust = SftpHostKeys.Matches(credentials.HostKey, key.FingerPrintSHA256);
            if (!key.CanTrust)
                refusedKey = $"{key.HostKeyName} {SftpHostKeys.Prefix}{key.FingerPrintSHA256.TrimEnd('=')}";
        };
        try
        {
            await SftpErrors.RunAsync(() => client.ConnectAsync(cancellationToken));
        }
        catch (Exception error)
        {
            client.Dispose();
            if (refusedKey is not null && error is not OperationCanceledException)
                throw new SftpHostKeyException(refusedKey);
            throw;
        }
        return new SftpSession(client);
    }

    private static bool Unreached(RemoteStorageException error) =>
        error.Kind == RemoteErrorKind.Unavailable && error.InnerException is SocketException;

    /// <summary>
    /// The password (also offered as keyboard-interactive: servers often take only that one), or the private key.
    /// </summary>
    private static AuthenticationMethod[] SignIns(SftpCredentials credentials)
    {
        if (credentials.Key is { } key)
            return [new PrivateKeyAuthenticationMethod(credentials.Name, KeyOf(key, credentials.Passphrase))];
        var password = credentials.Password ?? "";
        var interactive = new KeyboardInteractiveAuthenticationMethod(credentials.Name);
        interactive.AuthenticationPrompt += (_, prompt) =>
        {
            foreach (var asked in prompt.Prompts)
                asked.Response = password;
        };
        return [new PasswordAuthenticationMethod(credentials.Name, password), interactive];
    }

    /// <summary>The key read; <see cref="RemoteErrorKind.Refused"/> when it can't be (or the passphrase is wrong).
    /// </summary>
    private static PrivateKeyFile KeyOf(string key, string? passphrase)
    {
        var text = new MemoryStream(Encoding.UTF8.GetBytes(key));
        try
        {
            return new PrivateKeyFile(text, string.IsNullOrEmpty(passphrase) ? null : passphrase);
        }
        catch (Exception error)
            when (error
                    is SshException
                        or ArgumentException
                        or InvalidOperationException
                        or FormatException
                        or NotSupportedException
            )
        {
            throw new RemoteStorageException(
                RemoteErrorKind.Refused,
                "The private key can't be read, or its passphrase is wrong.",
                inner: error
            );
        }
    }
}
