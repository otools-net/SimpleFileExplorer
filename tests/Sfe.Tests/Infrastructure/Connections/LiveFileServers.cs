using System.Diagnostics;
using System.Net.Sockets;
using System.Text;

namespace Otools.Net.Sfe.Tests.Infrastructure.Connections;

/// <summary>
/// What <c>SftpLiveTests</c> and <c>FtpLiveTests</c> do to the real servers of <c>agents/tools/sftp-check/</c> and
/// <c>ftp-check/</c> beyond their protocol: restart one's Docker container (its connections cut, as a server going
/// down) and wait until it greets again (<c>SSH-</c>, FTP's <c>220</c>).
/// </summary>
public static class LiveFileServers
{
    private static readonly TimeSpan ReadyLimit = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Restarts <paramref name="container"/> and waits for <paramref name="greeting"/> (its first bytes) at
    /// <paramref name="host"/>:<paramref name="port"/>.
    /// </summary>
    public static async Task RestartAsync(
        string container,
        string host,
        int port,
        string greeting,
        CancellationToken cancellationToken
    )
    {
        using var docker = Process.Start(
            new ProcessStartInfo("docker", ["restart", "-t", "1", container]) { RedirectStandardOutput = true }
        )!;
        await docker.WaitForExitAsync(cancellationToken);
        Assert.AreEqual(0, docker.ExitCode, $"docker restart {container} failed");
        await WaitForGreetingAsync(host, port, greeting, cancellationToken);
    }

    /// <summary>Docker's port answers before the server inside does: the server's own greeting says it is up.
    /// </summary>
    private static async Task WaitForGreetingAsync(
        string host,
        int port,
        string greeting,
        CancellationToken cancellationToken
    )
    {
        var until = DateTime.UtcNow + ReadyLimit;
        while (DateTime.UtcNow < until)
        {
            if (await GreetsAsync(host, port, greeting, cancellationToken))
                return;
            await Task.Delay(500, cancellationToken);
        }
        Assert.Fail($"{host}:{port} did not greet within {ReadyLimit}.");
    }

    private static async Task<bool> GreetsAsync(
        string host,
        int port,
        string greeting,
        CancellationToken cancellationToken
    )
    {
        using var client = new TcpClient();
        using var attempt = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        attempt.CancelAfter(TimeSpan.FromSeconds(3));
        try
        {
            await client.ConnectAsync(host == "localhost" ? "127.0.0.1" : host, port, attempt.Token);
            var said = new byte[greeting.Length];
            var read = await client.GetStream().ReadAtLeastAsync(said, said.Length, false, attempt.Token);
            return read == said.Length && Encoding.ASCII.GetString(said) == greeting;
        }
        catch (Exception error) when (error is SocketException or IOException or OperationCanceledException)
        {
            return false;
        }
    }
}
