using System.Buffers.Binary;
using Otools.Net.Sfe.Core.Pictures.Raw;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Pictures;

/// <summary>
/// Small RAW files written by the tests, laid out as cameras write them (TIFF 6.0 IFDs, Canon's CR2 and CR3,
/// Fujifilm's RAF header): only what SFE reads to find the preview, the sensor's data left out.
/// </summary>
internal static class RawFiles
{
    private const ushort Short = 3;
    private const ushort Long = 4;

    /// <summary>A real baseline JPEG, 160×120 (the media sample).</summary>
    public static byte[] Preview => File.ReadAllBytes(TestSamples.PathOf("testsrc-160x120.jpg"));

    /// <summary>A JPEG header alone: a baseline frame of this size (SFE reads no further to pick a preview).</summary>
    public static byte[] Baseline(int width, int height) => Frame(0xC0, width, height);

    /// <summary>A lossless JPEG header (SOF3), as the sensor data of CR2 files and many DNGs.</summary>
    public static byte[] Lossless(int width, int height) => Frame(0xC3, width, height);

    private static byte[] Frame(byte marker, int width, int height) =>
        [
            0xFF,
            0xD8,
            0xFF,
            marker,
            0,
            11,
            8,
            (byte)(height >> 8),
            (byte)height,
            (byte)(width >> 8),
            (byte)width,
            1,
            1,
            0x11,
            0,
            0xFF,
            0xD9,
        ];

    /// <summary>
    /// A CR2 file: IFD0 the full-size JPEG in one strip (old-style JPEG compression 6) with the orientation, IFD1 a
    /// small thumbnail (JPEGInterchangeFormat), IFD3 the sensor's lossless JPEG, larger.
    /// </summary>
    public static byte[] Cr2(byte[] preview, int orientation)
    {
        var tiff = new TiffLayout();
        byte[] thumbnail = Baseline(160, 120);
        byte[] sensor = Lossless(6000, 4000);
        tiff.Ifd(
            chained: true,
            [
                (0x0103, Short, () => 6),
                (0x0111, Long, () => tiff.BlobAt(0)),
                (0x0112, Short, () => (uint)orientation),
                (0x0117, Long, () => (uint)preview.Length),
            ]
        );
        tiff.Ifd(chained: true, [(0x0201, Long, () => tiff.BlobAt(1)), (0x0202, Long, () => (uint)thumbnail.Length)]);
        tiff.Ifd(chained: true, [(0x0103, Short, () => 1)]);
        tiff.Ifd(
            chained: false,
            [(0x0103, Short, () => 6), (0x0111, Long, () => tiff.BlobAt(2)), (0x0117, Long, () => (uint)sensor.Length)]
        );
        return tiff.Build(preview, thumbnail, sensor);
    }

    /// <summary>
    /// A NEF file: IFD0 a small thumbnail strip, SubIFD 0 the full-size JPEG (JpgFromRaw), SubIFD 1 the raw data.
    /// </summary>
    public static byte[] Nef(byte[] preview, int orientation)
    {
        var tiff = new TiffLayout();
        byte[] sensor = Lossless(6000, 4000);
        tiff.Ifd(
            chained: false,
            [(0x0103, Short, () => 1), (0x0112, Short, () => (uint)orientation), (0x014A, Long, () => tiff.IfdAt(1))]
        );
        tiff.Ifd(
            chained: false,
            [(0x00FE, Long, () => 1), (0x0201, Long, () => tiff.BlobAt(0)), (0x0202, Long, () => (uint)preview.Length)]
        );
        tiff.Ifd(
            chained: false,
            [(0x0103, Short, () => 7), (0x0111, Long, () => tiff.BlobAt(1)), (0x0117, Long, () => (uint)sensor.Length)]
        );
        return tiff.Build(preview, sensor);
    }

    /// <summary>
    /// A RAF file: its header, then the JPEG at the offset it gives (the orientation in the JPEG's EXIF).
    /// </summary>
    public static byte[] Raf(byte[] preview, int orientation)
    {
        var jpeg = JpegOrientation.Apply(preview, orientation);
        var bytes = new byte[100 + jpeg.Length];
        "FUJIFILMCCD-RAW 0201FF383501"u8.CopyTo(bytes);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(84), 100);
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(88), (uint)jpeg.Length);
        jpeg.CopyTo(bytes.AsSpan(100));
        return bytes;
    }

    /// <summary>
    /// A CR3 file: ftyp, moov with Canon's uuid box holding CMT1 (a TIFF IFD0 with the orientation) and two tracks
    /// whose first samples are a small JPEG and the full-size one (co64 and stco), then mdat.
    /// </summary>
    public static byte[] Cr3(byte[] preview, int orientation)
    {
        var small = Baseline(1620, 1080);
        var ftyp = Box("ftyp", [.. "crx "u8, 0, 0, 0, 1, .. "crx isom"u8]);
        var cmt1 = new TiffLayout();
        cmt1.Ifd(chained: false, [(0x0112, Short, () => (uint)orientation)]);
        var uuid = Box("uuid", [.. new byte[16], .. Box("CMT1", cmt1.Build())]);
        byte[] Moov(long smallAt, long previewAt) =>
            Box(
                "moov",
                [
                    .. uuid,
                    .. Track(small.Length, smallAt, large: false),
                    .. Track(preview.Length, previewAt, large: true),
                ]
            );
        var dataAt = ftyp.Length + Moov(0, 0).Length + 8;
        return [.. ftyp, .. Moov(dataAt, dataAt + small.Length), .. Box("mdat", [.. small, .. preview])];
    }

    private static byte[] Track(int size, long offset, bool large)
    {
        byte[] stsz = Box("stsz", [0, 0, 0, 0, .. U32(0), .. U32(1), .. U32((uint)size)]);
        byte[] chunks = large
            ? Box("co64", [0, 0, 0, 0, .. U32(1), .. U32((uint)(offset >> 32)), .. U32((uint)offset)])
            : Box("stco", [0, 0, 0, 0, .. U32(1), .. U32((uint)offset)]);
        return Box("trak", Box("mdia", Box("minf", Box("stbl", [.. stsz, .. chunks]))));
    }

    private static byte[] Box(string type, byte[] body) =>
        [.. U32((uint)body.Length + 8), .. System.Text.Encoding.Latin1.GetBytes(type), .. body];

    private static byte[] U32(uint value)
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(bytes, value);
        return bytes;
    }

    /// <summary>A little-endian TIFF block: IFDs from offset 8, one after the other, then the blobs.</summary>
    private sealed class TiffLayout
    {
        private readonly List<(bool Chained, (ushort Tag, ushort Type, Func<uint> Value)[] Entries)> _ifds = [];
        private byte[][] _blobs = [];

        public void Ifd(bool chained, (ushort Tag, ushort Type, Func<uint> Value)[] entries) =>
            _ifds.Add((chained, entries));

        public uint IfdAt(int index) => (uint)(8 + _ifds.Take(index).Sum(ifd => 6 + 12 * ifd.Entries.Length));

        public uint BlobAt(int index) => IfdAt(_ifds.Count) + (uint)_blobs.Take(index).Sum(blob => blob.Length);

        public byte[] Build(params byte[][] blobs)
        {
            _blobs = blobs;
            var bytes = new byte[BlobAt(blobs.Length)];
            "II"u8.CopyTo(bytes);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(2), 42);
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), 8);
            for (var i = 0; i < _ifds.Count; i++)
                WriteIfd(bytes, i);
            for (var i = 0; i < blobs.Length; i++)
                blobs[i].CopyTo(bytes.AsSpan((int)BlobAt(i)));
            return bytes;
        }

        private void WriteIfd(byte[] bytes, int index)
        {
            var (chained, entries) = _ifds[index];
            var at = (int)IfdAt(index);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(at), (ushort)entries.Length);
            foreach (var (tag, type, value) in entries.OrderBy(entry => entry.Tag))
            {
                at += 2;
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(at), tag);
                BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(at + 2), type);
                BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(at + 4), 1);
                if (type == Short)
                    BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(at + 8), (ushort)value());
                else
                    BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(at + 8), value());
                at += 10;
            }

            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(at + 2), chained ? IfdAt(index + 1) : 0);
        }
    }
}
