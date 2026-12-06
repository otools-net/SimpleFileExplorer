using System.Buffers.Binary;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Pictures.Heif;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Pictures;

/// <summary>
/// The HEIF reader on the committed samples (<c>tests/samples/formats/</c>, made by make-formats.mjs from the
/// specification) and on malformed copies of them: what it finds needs no ffmpeg.
/// </summary>
[TestClass]
public sealed class HeifReaderTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void APlainPictureIsOneTileUpright()
    {
        var picture = Read(Sample("still.heic"))!;

        Assert.AreEqual(64, picture.Width);
        Assert.AreEqual(48, picture.Height);
        Assert.HasCount(1, picture.Tiles);
        Assert.AreEqual(0, picture.Columns);
        Assert.IsEmpty(picture.Filters);
        Assert.AreEqual(new PixelSize(64, 48), picture.Shown);
    }

    [TestMethod]
    public void AGridIsPutTogetherCroppedAndTurned()
    {
        var picture = Read(Sample("grid-rotated.heic"))!;

        Assert.HasCount(4, picture.Tiles);
        Assert.AreEqual(2, picture.Columns);
        CollectionAssert.AreEqual(
            new[] { "tile=2x2", "crop=120:90:0:0", "transpose=cclock" },
            picture.Filters.ToArray(),
            "irot 1 is a quarter turn anticlockwise"
        );
        Assert.AreEqual(new PixelSize(90, 120), picture.Shown);
    }

    [TestMethod]
    public async Task TheBitstreamIsEachTilesParameterSetsAndNalUnits()
    {
        var bytes = Sample("grid-rotated.heic");
        var picture = Read(bytes)!;
        using var output = new MemoryStream();

        await HeifBitstream.WriteAsync(new MemoryStream(bytes), picture, output, TestContext.CancellationToken);

        var stream = output.ToArray();
        // A VPS (NAL type 32: 0x40 0x01) after a start code opens it, and each of the four tiles.
        Assert.IsTrue(stream.AsSpan().StartsWith((byte[])[0, 0, 0, 1, 0x40, 0x01]));
        Assert.AreEqual(4, Occurrences(stream, [0, 0, 0, 1, 0x40, 0x01]));
        Assert.IsGreaterThan(picture.CodedLength, (long)stream.Length);
    }

    [TestMethod]
    public void LengthPrefixedNalUnitsGetStartCodes()
    {
        byte[] data = [0, 0, 0, 2, 0x26, 0x01, 0, 0, 0, 1, 0x02];

        CollectionAssert.AreEqual(
            new byte[] { 0, 0, 0, 1, 0x26, 0x01, 0, 0, 0, 1, 0x02 },
            HeifBitstream.ToAnnexB(data, 4)
        );
        Assert.ThrowsExactly<FormatException>(() => HeifBitstream.ToAnnexB([0, 0, 0, 9, 1], 4));
        Assert.ThrowsExactly<FormatException>(() => HeifBitstream.ToAnnexB([0, 0, 0, 0], 4));
        Assert.ThrowsExactly<FormatException>(() => HeifBitstream.ToAnnexB([0, 0], 4));
    }

    [TestMethod]
    public void OtherFilesAreNotPictures()
    {
        Assert.IsNull(Read(File.ReadAllBytes(TestSamples.PathOf("testsrc-160x120.jpg"))));
        Assert.IsNull(Read([]));
        Assert.IsNull(Read(new byte[100]));
        // A movie: ftyp then moov, no meta box.
        Assert.IsNull(Read(File.ReadAllBytes(TestSamples.PathOf("testsrc-1s-320x180.mp4"))));
    }

    [TestMethod]
    public void ACodecOtherThanHevcIsLeftToFfmpeg()
    {
        var bytes = Sample("still.heic");
        Replace(bytes, "hvc1"u8, "av01"u8);

        Assert.IsNull(Read(bytes));
    }

    [TestMethod]
    public void AFileCutInItsMetaBoxHasNoPicture()
    {
        var bytes = Sample("still.heic");
        var meta = IndexOf(bytes, "meta"u8) - 4;

        Assert.IsNull(Read(bytes[..(meta + 60)]));
    }

    [TestMethod]
    public void BoxSizesBeyondTheirParentAreMalformed()
    {
        var bytes = Sample("still.heic");
        var iinf = IndexOf(bytes, "iinf"u8) - 4;
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(iinf), 0x7FFFFFF0);

        Assert.ThrowsExactly<FormatException>(() => Read(bytes));
    }

    [TestMethod]
    public void AGridWithAMissingTileIsMalformed()
    {
        var bytes = Sample("grid-rotated.heic");
        // The grid's description says 2 rows and 2 columns: make it 3 rows, one tile short.
        var idat = IndexOf(bytes, "idat"u8) + 4;
        bytes[idat + 2] = 2;

        Assert.ThrowsExactly<FormatException>(() => Read(bytes));
    }

    [TestMethod]
    public void AMetaBoxLargerThanTheLimitIsNotRead()
    {
        // A meta box claiming more than the limit is skipped, not read into memory.
        var bytes = Sample("still.heic");
        var meta = IndexOf(bytes, "meta"u8) - 4;
        var huge = new byte[meta + 8 + HeifReader.MaxMetaBytes + 16];
        bytes.AsSpan(0, meta).CopyTo(huge);
        BinaryPrimitives.WriteUInt32BigEndian(huge.AsSpan(meta), (uint)(HeifReader.MaxMetaBytes + 24));
        "meta"u8.CopyTo(huge.AsSpan(meta + 4));

        Assert.IsNull(Read(huge));
    }

    [TestMethod]
    public async Task DataBeyondTheEndOfTheFileStopsTheBitstream()
    {
        var bytes = Sample("still.heic");
        var picture = Read(bytes)!;
        var cut = bytes[..(IndexOf(bytes, "mdat"u8) + 10)];

        await Assert.ThrowsExactlyAsync<FormatException>(() =>
            HeifBitstream.WriteAsync(new MemoryStream(cut), picture, Stream.Null, TestContext.CancellationToken)
        );
    }

    private static HeifPicture? Read(byte[] bytes) => HeifReader.Read(new MemoryStream(bytes));

    private static byte[] Sample(string name) => File.ReadAllBytes(TestSamples.FormatOf(name));

    private static int IndexOf(byte[] bytes, ReadOnlySpan<byte> value) => bytes.AsSpan().IndexOf(value);

    private static void Replace(byte[] bytes, ReadOnlySpan<byte> from, ReadOnlySpan<byte> to)
    {
        for (var at = bytes.AsSpan().IndexOf(from); at >= 0; at = bytes.AsSpan().IndexOf(from))
            to.CopyTo(bytes.AsSpan(at));
    }

    private static int Occurrences(byte[] bytes, byte[] value)
    {
        var count = 0;
        for (var at = 0; at <= bytes.Length - value.Length; at++)
        {
            if (bytes.AsSpan(at).StartsWith(value))
                count++;
        }

        return count;
    }
}
