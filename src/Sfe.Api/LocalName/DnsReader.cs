using System.Buffers.Binary;
using System.Text;

namespace Otools.Net.Sfe.Api.LocalName;

/// <summary>
/// Reads DNS messages (RFC 1035 §4.1), names compressed or not (§4.1.4). Whatever arrives on port 5353 comes from any
/// device of the network: a message that is cut short, points outside itself or loops is refused (null), never trusted.
/// </summary>
public sealed class DnsReader
{
    /// <summary>Pointers followed at most while reading one name: more means a loop.</summary>
    private const int MaxJumps = 32;

    private readonly byte[] _packet;
    private int _offset;

    private DnsReader(byte[] packet) => _packet = packet;

    /// <summary>The message in <paramref name="packet"/>; null when it isn't a well-formed DNS message.</summary>
    public static DnsMessage? Read(byte[] packet)
    {
        try
        {
            return new DnsReader(packet).ReadMessage();
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private DnsMessage ReadMessage()
    {
        var id = ReadUInt16();
        var flags = ReadUInt16();
        var counts = new int[4];
        for (var i = 0; i < counts.Length; i++)
            counts[i] = ReadUInt16();

        var questions = new List<DnsQuestion>(counts[0]);
        for (var i = 0; i < counts[0]; i++)
            questions.Add(ReadQuestion());
        return new DnsMessage(
            id,
            IsResponse: (flags & 0x8000) != 0,
            questions,
            ReadRecords(counts[1]),
            ReadRecords(counts[2]),
            ReadRecords(counts[3])
        );
    }

    private DnsQuestion ReadQuestion()
    {
        var name = ReadName();
        var type = ReadUInt16();
        var questionClass = ReadUInt16();
        return new DnsQuestion(name, type, (questionClass & DnsTypes.TopBit) != 0);
    }

    private List<DnsRecord> ReadRecords(int count)
    {
        var records = new List<DnsRecord>(Math.Min(count, 64));
        for (var i = 0; i < count; i++)
        {
            var name = ReadName();
            var type = ReadUInt16();
            var recordClass = ReadUInt16();
            var ttl = BinaryPrimitives.ReadUInt32BigEndian(Take(4));
            var length = ReadUInt16();
            records.Add(new DnsRecord(name, type, recordClass, ttl, Take(length).ToArray()));
        }

        return records;
    }

    /// <summary>A name at the current offset, following compression pointers (the offset ends after the first one).
    /// </summary>
    private string ReadName()
    {
        var labels = new List<string>();
        var position = _offset;
        var resume = -1;
        for (var jumps = 0; ; )
        {
            var length = ByteAt(position);
            if (length == 0)
            {
                _offset = resume >= 0 ? resume : position + 1;
                return string.Join('.', labels);
            }

            if ((length & 0xC0) == 0xC0)
            {
                if (++jumps > MaxJumps)
                    throw new FormatException("A name's pointers loop.");
                if (resume < 0)
                    resume = position + 2;
                position = ((length & 0x3F) << 8) | ByteAt(position + 1);
                continue;
            }

            if (length > 63)
                throw new FormatException("A label is longer than 63 bytes.");
            labels.Add(Encoding.UTF8.GetString(Slice(position + 1, length)));
            position += 1 + length;
        }
    }

    private ushort ReadUInt16() => BinaryPrimitives.ReadUInt16BigEndian(Take(2));

    private ReadOnlySpan<byte> Take(int count)
    {
        var bytes = Slice(_offset, count);
        _offset += count;
        return bytes;
    }

    private ReadOnlySpan<byte> Slice(int start, int count) =>
        start >= 0 && count >= 0 && start + count <= _packet.Length
            ? _packet.AsSpan(start, count)
            : throw new FormatException("The message is cut short.");

    private int ByteAt(int position) => Slice(position, 1)[0];
}
