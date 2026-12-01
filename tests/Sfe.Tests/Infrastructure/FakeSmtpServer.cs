using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Otools.Net.Sfe.Tests.Infrastructure;

/// <summary>
/// An SMTP server on this computer for the tests of <c>SmtpMailSender</c>: plain text only (the encryption is checked
/// on real servers, agents/tools/mail-check/), one session at a time, the answers to sign-in and recipients set by the
/// test. It keeps what it was told: the commands, the sign-in, each message's text.
/// </summary>
public sealed class FakeSmtpServer : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _serving;

    public FakeSmtpServer()
    {
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _serving = ServeAsync();
    }

    public int Port { get; }

    /// <summary>The answer to <c>AUTH</c>.</summary>
    public string AuthReply { get; set; } = "235 2.7.0 Authentication successful";

    /// <summary>The answer to each <c>RCPT TO</c>.</summary>
    public string RecipientReply { get; set; } = "250 2.1.5 OK";

    /// <summary>The commands received, in order (the sign-in's payload as sent).</summary>
    public ConcurrentQueue<string> Commands { get; } = new();

    /// <summary>The user name and password of the last <c>AUTH PLAIN</c>.</summary>
    public (string User, string Password)? SignedInAs { get; private set; }

    /// <summary>Each message's text as received (headers and body, dots unstuffed).</summary>
    public ConcurrentQueue<string> Messages { get; } = new();

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        _listener.Stop();
        try
        {
            await _serving;
        }
        catch (Exception ex) when (ex is OperationCanceledException or SocketException or ObjectDisposedException) { }
        _stop.Dispose();
    }

    private async Task ServeAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            using var client = await _listener.AcceptTcpClientAsync(_stop.Token);
            try
            {
                await ConverseAsync(client.GetStream());
            }
            catch (IOException) { }
        }
    }

    private async Task ConverseAsync(NetworkStream stream)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8);
        await using var writer = new StreamWriter(stream, new UTF8Encoding(false))
        {
            NewLine = "\r\n",
            AutoFlush = true,
        };
        await writer.WriteLineAsync("220 fake.test ESMTP");
        while (await reader.ReadLineAsync(_stop.Token) is { } line)
        {
            Commands.Enqueue(line);
            var verb = line.Split(' ', 2)[0].ToUpperInvariant();
            if (verb == "QUIT")
            {
                await writer.WriteLineAsync("221 2.0.0 Bye");
                return;
            }
            await writer.WriteLineAsync(await AnswerAsync(verb, line, reader, writer));
        }
    }

    private async Task<string> AnswerAsync(string verb, string line, StreamReader reader, StreamWriter writer) =>
        verb switch
        {
            "EHLO" => "250-fake.test\r\n250-AUTH PLAIN\r\n250 8BITMIME",
            "HELO" or "MAIL" or "RSET" or "NOOP" => "250 2.0.0 OK",
            "AUTH" => await SignInAsync(line, reader, writer),
            "RCPT" => RecipientReply,
            "DATA" => await ReceiveAsync(reader, writer),
            _ => "502 5.5.2 Not implemented",
        };

    private async Task<string> SignInAsync(string line, StreamReader reader, StreamWriter writer)
    {
        var parts = line.Split(' ');
        var payload = parts.Length > 2 ? parts[2] : null;
        if (payload is null)
        {
            await writer.WriteLineAsync("334 ");
            payload = await reader.ReadLineAsync(_stop.Token) ?? string.Empty;
        }
        var fields = Encoding.UTF8.GetString(Convert.FromBase64String(payload)).Split('\0');
        SignedInAs = (fields[1], fields[2]);
        return AuthReply;
    }

    private async Task<string> ReceiveAsync(StreamReader reader, StreamWriter writer)
    {
        await writer.WriteLineAsync("354 End data with <CR><LF>.<CR><LF>");
        var text = new StringBuilder();
        while (await reader.ReadLineAsync(_stop.Token) is { } line && line != ".")
            text.Append(line.StartsWith("..", StringComparison.Ordinal) ? line[1..] : line).Append("\r\n");
        Messages.Enqueue(text.ToString());
        return "250 2.0.0 Queued";
    }
}
