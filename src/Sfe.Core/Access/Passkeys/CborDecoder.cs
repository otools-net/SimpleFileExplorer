using System.Buffers.Binary;
using System.Text;

namespace Otools.Net.Sfe.Core.Access.Passkeys;

/// <summary>
/// Reads the part of CBOR (RFC 8949) that WebAuthn's messages use: unsigned and negative integers (as
/// <see cref="long"/>), byte strings (<see cref="byte"/>[]), text strings, arrays (<see cref="List{T}"/>), maps
/// (<see cref="Dictionary{TKey, TValue}"/> keyed by <see cref="long"/> or <see cref="string"/>), <c>true</c>,
/// <c>false</c> and <c>null</c>. Anything else (floats, tags, indefinite lengths, a key twice) is refused with
/// <see cref="FormatException"/>: an authenticator never sends it, so it is someone else's message.
/// </summary>
public sealed class CborDecoder(ReadOnlyMemory<byte> data)
{
    /// <summary>Nested arrays and maps taken (an attestation statement holds three levels at most).</summary>
    private const int MaxDepth = 8;

    /// <summary>Items taken in one array or map.</summary>
    private const int MaxItems = 1024;

    /// <summary>Where the next item starts.</summary>
    public int Position { get; private set; }

    /// <summary>One whole item of <paramref name="data"/>, which must hold nothing after it.</summary>
    public static object? DecodeWhole(ReadOnlyMemory<byte> data)
    {
        var decoder = new CborDecoder(data);
        var item = decoder.Read();
        if (decoder.Position != data.Length)
            throw new FormatException("Bytes follow the CBOR item.");
        return item;
    }

    /// <summary>The next item; <see cref="Position"/> moves past it.</summary>
    public object? Read() => Read(0);

    private object? Read(int depth)
    {
        if (depth > MaxDepth)
            throw new FormatException("CBOR nested too deep.");
        var initial = Take(1)[0];
        var major = initial >> 5;
        var info = initial & 0x1F;
        return major switch
        {
            0 => Integer(Argument(info)),
            1 => -1 - Integer(Argument(info)),
            2 => Take(Length(info)).ToArray(),
            3 => DecodeText(Take(Length(info))),
            4 => ReadArray(Count(info), depth),
            5 => ReadMap(Count(info), depth),
            7 => Simple(info),
            _ => throw new FormatException("CBOR tags are not taken."),
        };
    }

    private static long Integer(ulong value) =>
        value <= long.MaxValue ? (long)value : throw new FormatException("A CBOR integer is too large.");

    private List<object?> ReadArray(int count, int depth)
    {
        var items = new List<object?>(count);
        for (var i = 0; i < count; i++)
            items.Add(Read(depth + 1));
        return items;
    }

    private Dictionary<object, object?> ReadMap(int count, int depth)
    {
        var map = new Dictionary<object, object?>(count);
        for (var i = 0; i < count; i++)
        {
            var key = Read(depth + 1) switch
            {
                long number => (object)number,
                string text => text,
                _ => throw new FormatException("A CBOR map key is neither a number nor a text."),
            };
            if (!map.TryAdd(key, Read(depth + 1)))
                throw new FormatException("A CBOR map holds a key twice.");
        }
        return map;
    }

    private static object? Simple(int info) =>
        info switch
        {
            20 => false,
            21 => true,
            22 => null,
            _ => throw new FormatException("CBOR floats and other simple values are not taken."),
        };

    private static string DecodeText(ReadOnlySpan<byte> bytes)
    {
        try
        {
            return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes);
        }
        catch (DecoderFallbackException e)
        {
            throw new FormatException("A CBOR text is not UTF-8.", e);
        }
    }

    /// <summary>The number an item's first byte announces (its value, length or count).</summary>
    private ulong Argument(int info) =>
        info switch
        {
            < 24 => (ulong)info,
            24 => Take(1)[0],
            25 => BinaryPrimitives.ReadUInt16BigEndian(Take(2)),
            26 => BinaryPrimitives.ReadUInt32BigEndian(Take(4)),
            27 => BinaryPrimitives.ReadUInt64BigEndian(Take(8)),
            _ => throw new FormatException("CBOR indefinite lengths are not taken."),
        };

    private int Length(int info)
    {
        var length = Argument(info);
        if (length > (ulong)(data.Length - Position))
            throw new FormatException("A CBOR string runs past the end.");
        return (int)length;
    }

    private int Count(int info)
    {
        var count = Argument(info);
        if (count > MaxItems)
            throw new FormatException("Too many items in a CBOR array or map.");
        return (int)count;
    }

    private ReadOnlySpan<byte> Take(int count)
    {
        if (count > data.Length - Position)
            throw new FormatException("The CBOR data ends too soon.");
        var bytes = data.Span.Slice(Position, count);
        Position += count;
        return bytes;
    }
}
