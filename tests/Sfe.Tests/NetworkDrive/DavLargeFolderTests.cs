using System.Net;
using System.Xml;

namespace Otools.Net.Sfe.Tests.NetworkDrive;

/// <summary>
/// A folder of 20 000 entries listed through the network drive: one well-formed answer of every entry, sent as it is
/// written (no length known in advance), read here as a stream (DavMultiStatusTests checks that the first items leave
/// before the folder is read whole).
/// </summary>
[TestClass]
public sealed class DavLargeFolderTests : DavTestBase
{
    private const int Entries = 20_000;

    [TestMethod]
    public async Task AFolderOfTwentyThousandEntriesIsStreamedWhole()
    {
        var world = await WorldAsync(Factory());
        var folder = Directory.CreateDirectory(Library.FullPath("Many")).FullName;
        for (var i = 0; i < Entries; i++)
            await File.Create(Path.Combine(folder, $"f{i:D5}.txt")).DisposeAsync();

        using var request = new HttpRequestMessage(new HttpMethod("PROPFIND"), world.At("Many/"));
        request.Headers.Add("Depth", "1");
        using var response = await Drive(world).SendAsync(request, HttpCompletionOption.ResponseHeadersRead, Token);
        await using var body = await response.Content.ReadAsStreamAsync(Token);
        var responses = await CountResponsesAsync(body);

        Assert.AreEqual((HttpStatusCode)207, response.StatusCode);
        Assert.IsNull(response.Content.Headers.ContentLength, "Sent as written, not measured first");
        Assert.AreEqual(Entries + 1, responses);
    }

    private static async Task<int> CountResponsesAsync(Stream body)
    {
        using var reader = XmlReader.Create(body, new XmlReaderSettings { Async = true });
        var count = 0;
        while (await reader.ReadAsync())
        {
            if (reader is { NodeType: XmlNodeType.Element, LocalName: "response", NamespaceURI: "DAV:" })
                count++;
        }
        return count;
    }
}
