using System.Text;
using System.Xml.Linq;
using Otools.Net.Sfe.Api.Endpoints.WebDav;

namespace Otools.Net.Sfe.Tests.NetworkDrive;

/// <summary>
/// The PROPFIND answer is written as the folder is read (<see cref="DavMultiStatus"/>): the first items reach the
/// client long before the folder's last entry is read, and an error halfway still ends a well-formed document.
/// </summary>
[TestClass]
public sealed class DavMultiStatusTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task ItemsAreSentAsTheyAreReadNotOnceTheFolderIsWhole()
    {
        var read = 0;
        var body = new WatchedStream(() => read);
        IEnumerable<DavEntry> Entries()
        {
            for (var i = 0; i < 20_000; i++)
            {
                read++;
                yield return DavEntry.Collection($"/dav/s/f{i}/", $"f{i}");
            }
        }

        var cut = await DavMultiStatus.WriteAsync(
            body,
            Entries(),
            DavPropfind.All,
            null,
            TestContext.CancellationToken
        );

        Assert.IsNull(cut);
        Assert.IsLessThanOrEqualTo(DavMultiStatus.SendEvery, body.ReadAtFirstWrite, "Sent before the folder was read");
        Assert.IsGreaterThan(20_000 / DavMultiStatus.SendEvery, body.Writes);
        var document = XDocument.Parse(Encoding.UTF8.GetString(body.ToArray()));
        Assert.AreEqual(20_000, document.Descendants(XName.Get("response", "DAV:")).Count());
    }

    [TestMethod]
    public async Task AnErrorHalfwayEndsTheDocumentCleanly()
    {
        IEnumerable<DavEntry> Entries()
        {
            yield return DavEntry.Collection("/dav/s/a/", "a");
            throw new IOException("The drive went away");
        }
        using var body = new MemoryStream();

        var cut = await DavMultiStatus.WriteAsync(
            body,
            Entries(),
            DavPropfind.All,
            null,
            TestContext.CancellationToken
        );

        Assert.IsInstanceOfType<IOException>(cut);
        var document = XDocument.Parse(Encoding.UTF8.GetString(body.ToArray()));
        Assert.AreEqual(1, document.Descendants(XName.Get("response", "DAV:")).Count());
    }

    /// <summary>A body that notes how many items were read when it was first written to.</summary>
    private sealed class WatchedStream(Func<int> read) : MemoryStream
    {
        public int ReadAtFirstWrite { get; private set; } = -1;

        public int Writes { get; private set; }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            Note();
            return base.WriteAsync(buffer, offset, count, cancellationToken);
        }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            Note();
            return base.WriteAsync(buffer, cancellationToken);
        }

        private void Note()
        {
            if (Writes++ == 0)
                ReadAtFirstWrite = read();
        }
    }
}
