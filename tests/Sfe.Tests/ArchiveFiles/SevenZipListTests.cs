using Otools.Net.Sfe.Core.Files.Compression.Reading;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.ArchiveFiles;

/// <summary>
/// The size of a 7z's list read from its headers (<see cref="SevenZipList.UnpackedSize"/>), to the byte.
/// </summary>
[TestClass]
public sealed class SevenZipListTests
{
    [TestMethod]
    [DataRow("tree-solid.7z", 542L)]
    [DataRow("tree-files-encrypted.7z", 574L)]
    [DataRow("tree-names-encrypted.7z", 574L)]
    public void TheListsSizeIsTheLargestOutputOfItsStreams(string sample, long expected)
    {
        using var stream = File.OpenRead(TestSamples.ArchiveOf(sample));

        Assert.AreEqual(expected, SevenZipList.UnpackedSize(stream));
    }
}
