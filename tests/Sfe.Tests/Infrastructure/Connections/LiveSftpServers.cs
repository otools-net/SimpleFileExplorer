using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using Otools.Net.Sfe.Core.Connections.Sftp;

namespace Otools.Net.Sfe.Tests.Infrastructure;

/// <summary>
/// What <c>SftpLiveTests</c> do to the real servers of <c>agents/tools/sftp-check/</c> beyond SFTP: restart one's
/// Docker container (its connections cut, as a server going down) and wait until it answers SSH again.
/// </summary>
public static class LiveSftpServers
{
    private static readonly TimeSpan ReadyLimit = TimeSpan.FromSeconds(60);

    /// <summary>Restarts <paramref name="container"/> and waits for the SSH greeting at <paramref name="address"/>.
    /// </summary>
    public static async Task RestartAsync(string container, SftpAddress address, CancellationToken cancellationToken)
    {
        using var docker = Process.Start(
            new ProcessStartInfo("docker", ["restart", "-t", "1", container]) { RedirectStandardOutput = true }
        )!;
        await docker.WaitForExitAsync(cancellationToken);
        Assert.AreEqual(0, docker.ExitCode, $"docker restart {container} failed");
        await WaitForGreetingAsync(address, cancellationToken);
    }

    /// <summary>Docker's port answers before the server inside does: the server's own <c>SSH-</c> line says it is up.
    /// </summary>
    private static async Task WaitForGreetingAsync(SftpAddress address, CancellationToken cancellationToken)
    {
        var until = DateTime.UtcNow + ReadyLimit;
        while (DateTime.UtcNow < until)
        {
            if (await GreetsAsync(address, cancellationToken))
                return;
            await Task.Delay(500, cancellationToken);
        }
        Assert.Fail($"{address.Shown} did not answer SSH within {ReadyLimit}.");
    }

    private static async Task<bool> GreetsAsync(SftpAddress address, CancellationToken cancellationToken)
    {
        using var client = new TcpClient();
        using var attempt = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        attempt.CancelAfter(TimeSpan.FromSeconds(3));
        try
        {
            await client.ConnectAsync(
                address.Host == "localhost" ? "127.0.0.1" : address.Host,
                address.Port,
                attempt.Token
            );
            var greeting = new byte[4];
            var read = await client.GetStream().ReadAtLeastAsync(greeting, 4, false, attempt.Token);
            return read == 4 && Encoding.ASCII.GetString(greeting) == "SSH-";
        }
        catch (Exception error) when (error is SocketException or IOException or OperationCanceledException)
        {
            return false;
        }
    }
}
