using System.Buffers.Binary;

namespace Otools.Net.Sfe.Core.Pictures.Iso;

/// <summary>
/// Reads the big-endian fields of an ISO base media box (ISO/IEC 14496-12) in turn. Reading past the end throws
/// <see cref="FormatException"/>: a box cut short is a malformed file, never an out-of-range access.
/// </summary>
/// <param name="data">The box's body.</param>
internal ref struct IsoCursor(ReadOnlySpan<byte> data)
{
    private readonly ReadOnlySpan<byte> _data = data;

    /// <summary>Where the next field starts, from the start of the body.</summary>
    public int Position { get; private set; }

    /// <summary>Bytes left to read.</summary>
    public readonly int Remaining => _data.Length - Position;

    public byte U8() => Take(1)[0];

    public ushort U16() => BinaryPrimitives.ReadUInt16BigEndian(Take(2));

    public uint U32() => BinaryPrimitives.ReadUInt32BigEndian(Take(4));

    public ulong U64() => BinaryPrimitives.ReadUInt64BigEndian(Take(8));

    /// <summary>
    /// An unsigned number of <paramref name="size"/> bytes (0, 4 or 8, as iloc's fields; 0 reads nothing).
    /// </summary>
    public ulong Sized(int size) =>
        size switch
        {
            0 => 0,
            2 => U16(),
            4 => U32(),
            8 => U64(),
            _ => throw new FormatException($"A field of {size} bytes."),
        };

    /// <summary>16 bits for version 0 of a full box, 32 bits for later versions (item ids, counts).</summary>
    public uint Id(int version) => version == 0 ? U16() : U32();

    /// <summary>A four-character code (box or item type).</summary>
    public string FourCc() => System.Text.Encoding.Latin1.GetString(Take(4));

    /// <summary>The version and flags of a full box.</summary>
    public (int Version, int Flags) FullBox()
    {
        var value = U32();
        return ((int)(value >> 24), (int)(value & 0xFFFFFF));
    }

    public ReadOnlySpan<byte> Take(int count)
    {
        if (count < 0 || count > Remaining)
            throw new FormatException("A box ends before its fields.");
        var taken = _data.Slice(Position, count);
        Position += count;
        return taken;
    }

    public void Skip(int count) => Take(count);
}
