using System.Text;
using System.Xml;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// Writes a PROPFIND's <c>207 Multi-Status</c> as its items come (agents/docs/features/webdav-server.md, §3): each
/// <c>response</c> goes into a buffer that is sent every <see cref="SendEvery"/> items, so a folder of a million
/// entries is never held whole, and nothing is sorted. An error while the items are read ends the document cleanly
/// with what was written: the status line was already sent.
/// </summary>
public static class DavMultiStatus
{
    /// <summary>How many items are written between two sends.</summary>
    public const int SendEvery = 200;

    private const string Ok = "HTTP/1.1 200 OK";
    private const string NotFound = "HTTP/1.1 404 Not Found";

    private static readonly XmlWriterSettings Settings = new()
    {
        Encoding = new UTF8Encoding(false),
        CloseOutput = false,
        Indent = false,
    };

    /// <summary>
    /// Writes the answer of <paramref name="ask"/> for <paramref name="entries"/> to <paramref name="body"/>; gives
    /// back the error that cut the items short, if one did (the document is complete anyway).
    /// </summary>
    public static Task<Exception?> WriteAsync(
        Stream body,
        IEnumerable<DavEntry> entries,
        DavPropfind ask,
        DavQuota? quota,
        CancellationToken cancellationToken
    ) => WriteAsync(body, entries, new DavQuestionFor(ask, quota, null), cancellationToken);

    /// <summary>
    /// Writes the answer of <paramref name="question"/> for <paramref name="entries"/> to <paramref name="body"/>,
    /// their locks too; gives back the error that cut the items short, if one did.
    /// </summary>
    public static async Task<Exception?> WriteAsync(
        Stream body,
        IEnumerable<DavEntry> entries,
        DavQuestionFor question,
        CancellationToken cancellationToken
    )
    {
        using var buffer = new MemoryStream();
        using var writer = XmlWriter.Create(buffer, Settings);
        writer.WriteStartDocument();
        writer.WriteStartElement("d", "multistatus", DavName.Dav);
        Exception? cut = null;
        try
        {
            await WriteEntriesAsync(new Output(writer, buffer, body), entries, question, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            cut = ex;
        }
        writer.WriteEndElement();
        writer.WriteEndDocument();
        await SendAsync(new Output(writer, buffer, body), cancellationToken);
        return cut;
    }

    /// <summary>The XML writer, its buffer, and the stream the buffer is sent to.</summary>
    private sealed record Output(XmlWriter Writer, MemoryStream Buffer, Stream Body);

    private static async Task WriteEntriesAsync(
        Output output,
        IEnumerable<DavEntry> entries,
        DavQuestionFor question,
        CancellationToken cancellationToken
    )
    {
        var count = 0;
        foreach (var entry in entries)
        {
            WriteResponse(output.Writer, entry, question);
            if (++count % SendEvery == 0)
                await SendAsync(output, cancellationToken);
        }
    }

    private static async Task SendAsync(Output output, CancellationToken cancellationToken)
    {
        output.Writer.Flush();
        await output.Body.WriteAsync(
            output.Buffer.GetBuffer().AsMemory(0, (int)output.Buffer.Length),
            cancellationToken
        );
        await output.Body.FlushAsync(cancellationToken);
        output.Buffer.SetLength(0);
    }

    /// <summary>One item: its href, the properties it has (200), and those asked for that it hasn't (404).</summary>
    private static void WriteResponse(XmlWriter writer, DavEntry entry, DavQuestionFor question)
    {
        var (ask, quota) = (question.Ask, question.Quota);
        writer.WriteStartElement("d", "response", DavName.Dav);
        writer.WriteElementString("d", "href", DavName.Dav, entry.Href);
        var names = DavProperties.Asked(entry, ask, quota).ToList();
        var found = names.Where(name => DavProperties.Value(entry, name, quota) is not null).ToList();
        var missing = names.Except(found).ToList();
        if (found.Count > 0)
            WritePropstat(writer, found, Ok, name => WriteValue(writer, entry, name, question));
        if (missing.Count > 0)
            WritePropstat(writer, missing, NotFound, name => WriteName(writer, name));
        writer.WriteEndElement();
    }

    private static void WritePropstat(XmlWriter writer, List<DavName> names, string status, Action<DavName> write)
    {
        writer.WriteStartElement("d", "propstat", DavName.Dav);
        writer.WriteStartElement("d", "prop", DavName.Dav);
        names.ForEach(write);
        writer.WriteEndElement();
        writer.WriteElementString("d", "status", DavName.Dav, status);
        writer.WriteEndElement();
    }

    /// <summary>A property with its value (only its name for <c>propname</c>).</summary>
    private static void WriteValue(XmlWriter writer, DavEntry entry, DavName name, DavQuestionFor question)
    {
        if (question.Ask.Mode == DavPropfindMode.PropName)
        {
            WriteName(writer, name);
            return;
        }
        StartElement(writer, name);
        if (name == DavProperties.ResourceType && entry.IsFolder)
            writer.WriteElementString("d", "collection", DavName.Dav, null);
        else if (name == DavProperties.SupportedLock)
            DavLockXml.WriteSupported(writer);
        else if (name == DavProperties.LockDiscovery)
            question.Locks?.Write(writer, entry);
        else if (!DavProperties.IsStructured(name))
            writer.WriteString(DavProperties.Value(entry, name, question.Quota));
        writer.WriteEndElement();
    }

    private static void WriteName(XmlWriter writer, DavName name)
    {
        StartElement(writer, name);
        writer.WriteEndElement();
    }

    /// <summary>Short prefixes for WebDAV's and Microsoft's names; others get one declared where they are.</summary>
    private static void StartElement(XmlWriter writer, DavName name)
    {
        var prefix = name.Namespace switch
        {
            DavName.Dav => "d",
            DavName.Microsoft => "z",
            "" => "",
            _ => null,
        };
        writer.WriteStartElement(prefix, name.Local, name.Namespace);
    }
}
