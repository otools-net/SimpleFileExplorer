using System.Buffers.Binary;
using System.Text;

namespace Otools.Net.Sfe.Api.LocalName;

/// <summary>
/// Writes DNS messages (RFC 1035 §4.1) in network byte order. Names are written whole, without compression: the
/// responder's messages are a few hundred bytes, far under mDNS's 1 500 (RFC 6762 §17).
/// </summary>
public static class DnsWriter
{
    /// <summary>A response's flags: QR (a response) and AA (authoritative), as mDNS requires (RFC 6762 §18.2, §18.4).
    /// </summary>
    private const ushort ResponseFlags = 0x8400;

    /// <summary>The message as sent on the wire.</summary>
    public static byte[] Write(DnsMessage message)
    {
        var bytes = new List<byte>(512);
        WriteUInt16(bytes, message.Id);
        WriteUInt16(bytes, message.IsResponse ? ResponseFlags : (ushort)0);
        WriteUInt16(bytes, (ushort)message.Questions.Count);
        WriteUInt16(bytes, (ushort)message.Answers.Count);
        WriteUInt16(bytes, (ushort)message.Authorities.Count);
        WriteUInt16(bytes, (ushort)message.Additionals.Count);
        foreach (var question in message.Questions)
        {
            WriteName(bytes, question.Name);
            WriteUInt16(bytes, question.Type);
            var questionClass = DnsTypes.InternetClass | (question.UnicastWanted ? DnsTypes.TopBit : 0);
            WriteUInt16(bytes, (ushort)questionClass);
        }

        foreach (var record in message.Answers.Concat(message.Authorities).Concat(message.Additionals))
            WriteRecord(bytes, record);
        return [.. bytes];
    }

    /// <summary>A name as labels (each its length, then its UTF-8 bytes), ended by the empty root label.</summary>
    public static byte[] Name(string name)
    {
        var bytes = new List<byte>(name.Length + 2);
        WriteName(bytes, name);
        return [.. bytes];
    }

    /// <summary>A number of two bytes, in network byte order.</summary>
    public static byte[] UInt16(ushort value)
    {
        var bytes = new byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(bytes, value);
        return bytes;
    }

    private static void WriteRecord(List<byte> bytes, DnsRecord record)
    {
        WriteName(bytes, record.Name);
        WriteUInt16(bytes, record.Type);
        WriteUInt16(bytes, record.Class);
        var ttl = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(ttl, record.Ttl);
        bytes.AddRange(ttl);
        WriteUInt16(bytes, (ushort)record.Data.Length);
        bytes.AddRange(record.Data);
    }

    private static void WriteName(List<byte> bytes, string name)
    {
        foreach (var label in name.Split('.', StringSplitOptions.RemoveEmptyEntries))
        {
            var encoded = Encoding.UTF8.GetBytes(label);
            if (encoded.Length > 63)
                throw new ArgumentException($"The label '{label}' is longer than 63 bytes.", nameof(name));
            bytes.Add((byte)encoded.Length);
            bytes.AddRange(encoded);
        }

        bytes.Add(0);
    }

    private static void WriteUInt16(List<byte> bytes, ushort value) => bytes.AddRange(UInt16(value));
}
