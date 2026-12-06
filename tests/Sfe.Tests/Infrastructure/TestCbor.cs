using System.Text;

namespace Otools.Net.Sfe.Tests.Infrastructure;

/// <summary>
/// Writes the CBOR (RFC 8949) of a test authenticator: integers, byte strings, texts, arrays and maps (keys in the
/// order given), <c>true</c>, <c>false</c> and <c>null</c>.
/// </summary>
public static class TestCbor
{
    public static byte[] Encode(object? item)
    {
        using var stream = new MemoryStream();
        Write(stream, item);
        return stream.ToArray();
    }

    private static void Write(MemoryStream stream, object? item)
    {
        switch (item)
        {
            case null:
                stream.WriteByte(0xF6);
                break;
            case bool flag:
                stream.WriteByte(flag ? (byte)0xF5 : (byte)0xF4);
                break;
            case int or long:
                var number = Convert.ToInt64(item, System.Globalization.CultureInfo.InvariantCulture);
                Head(stream, number >= 0 ? 0 : 1, number >= 0 ? (ulong)number : (ulong)(-1 - number));
                break;
            case byte[] bytes:
                Head(stream, 2, (ulong)bytes.Length);
                stream.Write(bytes);
                break;
            case string text:
                var utf8 = Encoding.UTF8.GetBytes(text);
                Head(stream, 3, (ulong)utf8.Length);
                stream.Write(utf8);
                break;
            case IEnumerable<KeyValuePair<object, object?>> map:
                var pairs = map.ToList();
                Head(stream, 5, (ulong)pairs.Count);
                foreach (var (key, value) in pairs)
                {
                    Write(stream, key);
                    Write(stream, value);
                }
                break;
            case System.Collections.IEnumerable list:
                var items = list.Cast<object?>().ToList();
                Head(stream, 4, (ulong)items.Count);
                foreach (var element in items)
                    Write(stream, element);
                break;
            default:
                throw new ArgumentException($"Not written as CBOR: {item.GetType()}");
        }
    }

    private static void Head(MemoryStream stream, int major, ulong value)
    {
        var type = (byte)(major << 5);
        if (value < 24)
        {
            stream.WriteByte((byte)(type | (byte)value));
            return;
        }
        var (info, size) = value switch
        {
            <= byte.MaxValue => (24, 1),
            <= ushort.MaxValue => (25, 2),
            <= uint.MaxValue => (26, 4),
            _ => (27, 8),
        };
        stream.WriteByte((byte)(type | info));
        for (var i = size - 1; i >= 0; i--)
            stream.WriteByte((byte)(value >> (8 * i)));
    }
}
