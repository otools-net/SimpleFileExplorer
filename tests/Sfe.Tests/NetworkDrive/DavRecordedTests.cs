using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.NetworkDrive;

/// <summary>
/// Real clients' request sequences, recorded against a running SFE by
/// <c>agents/tools/webdav-check/sfe.sh --record</c> (<c>record.mjs</c>) and kept in
/// <c>tests/samples/webdav-recordings/</c>, replayed in order against the test server: each request must get the
/// status it got then. The lock tokens the server gives now replace the recorded ones, and an ETag the client sent
/// is the file's ETag now (the client had just read it).
/// </summary>
[TestClass]
public sealed partial class DavRecordedTests : DavWriteTestBase
{
    private static readonly string Recordings = Path.GetFullPath(
        Path.Combine(TestSamples.Folder, "..", "webdav-recordings")
    );

    /// <summary>
    /// davfs2 1.7.3 (Linux) mounts, writes a new file (LOCK of a missing name, then PUT with If and If-Match), edits
    /// it (LOCK, a conditional GET, PUT, UNLOCK), renames it (MOVE), makes a folder and deletes a file.
    /// </summary>
    [TestMethod]
    public async Task Davfs2SequenceReplays()
    {
        Library.AddFile("a b.txt", 15);
        Directory.CreateDirectory(Library.FullPath("Photos"));
        Directory.CreateDirectory(Library.FullPath("Empty folder"));
        Directory.CreateDirectory(Library.FullPath("Synced"));
        var world = await WorldAsync(Factory());

        await ReplayAsync(world, "davfs2-1.7.3.json");

        Assert.AreEqual(17, new FileInfo(Library.FullPath("davfs2-renamed.txt")).Length);
        Assert.IsTrue(Directory.Exists(Library.FullPath("davfs2-folder")));
        Assert.IsFalse(File.Exists(Library.FullPath("a b.txt")));
    }

    private async Task ReplayAsync(DavWorld world, string recording)
    {
        var drive = Drive(world);
        var tokens = new Dictionary<string, string>(StringComparer.Ordinal);
        using var file = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(Recordings, recording), Token));
        var step = 0;
        foreach (var record in file.RootElement.EnumerateArray())
        {
            step++;
            var expected = record.GetProperty("status").GetInt32();
            // The client's first try without a password: this client always sends one.
            if (expected == 401)
                continue;
            using var request = await RequestOfAsync(drive, world, record, tokens);
            using var response = await drive.SendAsync(request, Token);
            var text = await response.Content.ReadAsStringAsync(Token);
            Assert.AreEqual(
                expected,
                (int)response.StatusCode,
                $"step {step}: {request.Method} {request.RequestUri}: {text}"
            );
            if (record.TryGetProperty("lockToken", out var recorded))
            {
                tokens[recorded.GetString()!.Trim('<', '>')] = response
                    .Headers.GetValues("Lock-Token")
                    .Single()
                    .Trim('<', '>');
            }
        }
    }

    private async Task<HttpRequestMessage> RequestOfAsync(
        HttpClient drive,
        DavWorld world,
        JsonElement record,
        Dictionary<string, string> tokens
    )
    {
        var path = Spaced(world, record.GetProperty("path").GetString()!);
        var request = new HttpRequestMessage(new HttpMethod(record.GetProperty("method").GetString()!), path)
        {
            Content = BodyOf(record),
        };
        foreach (var header in record.GetProperty("headers").EnumerateObject())
        {
            var value = Spaced(world, header.Value.GetString()!);
            value = TokenPattern().Replace(value, m => tokens.GetValueOrDefault(m.Value, m.Value));
            switch (header.Name)
            {
                case "content-type" or "user-agent":
                    break;
                case "destination":
                    request.Headers.TryAddWithoutValidation("Destination", "http://localhost" + value);
                    break;
                case "if-match" or "if-none-match":
                    request.Headers.TryAddWithoutValidation(header.Name, await ETagAsync(drive, path) ?? value);
                    break;
                default:
                    request.Headers.TryAddWithoutValidation(header.Name, value);
                    break;
            }
        }
        return request;
    }

    private static HttpContent? BodyOf(JsonElement record)
    {
        if (record.TryGetProperty("body", out var body))
            return new StringContent(body.GetString()!, Encoding.UTF8, "application/xml");
        if (record.TryGetProperty("bodyLength", out var length))
            return new ByteArrayContent(Encoding.ASCII.GetBytes(new string('x', length.GetInt32())));
        return null;
    }

    /// <summary>The file's ETag now, as a HEAD gives it; null when there is none.</summary>
    private async Task<string?> ETagAsync(HttpClient drive, string path)
    {
        using var head = await drive.SendAsync(new HttpRequestMessage(HttpMethod.Head, path), Token);
        return head.StatusCode == HttpStatusCode.OK ? head.Headers.ETag?.Tag : null;
    }

    private static string Spaced(DavWorld world, string text) =>
        text.Replace("/dav/{space}", world.At().TrimEnd('/'), StringComparison.Ordinal);

    [GeneratedRegex("urn:uuid:[0-9a-f-]{36}")]
    private static partial Regex TokenPattern();
}
