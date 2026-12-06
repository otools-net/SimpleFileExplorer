using System.Globalization;
using System.Text;
using System.Xml;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// The XML of locks (RFC 4918, §14 and §15): <c>supportedlock</c> (exclusive and shared write locks) and the
/// <c>activelock</c>s of <c>lockdiscovery</c>, written in PROPFIND's answers and LOCK's.
/// </summary>
public static class DavLockXml
{
    /// <summary>The content of <c>supportedlock</c>: an exclusive and a shared write lock.</summary>
    public static void WriteSupported(XmlWriter writer)
    {
        foreach (var scope in new[] { "exclusive", "shared" })
        {
            writer.WriteStartElement("d", "lockentry", DavName.Dav);
            WriteWrapped(writer, "lockscope", scope);
            WriteWrapped(writer, "locktype", "write");
            writer.WriteEndElement();
        }
    }

    /// <summary>
    /// One <c>activelock</c>: its type, scope, depth, owner, time left, token and root (<paramref name="rootHref"/>).
    /// </summary>
    public static void WriteActive(XmlWriter writer, DavLock held, string rootHref, DateTimeOffset now)
    {
        writer.WriteStartElement("d", "activelock", DavName.Dav);
        WriteWrapped(writer, "locktype", "write");
        WriteWrapped(writer, "lockscope", held.Scope.Exclusive ? "exclusive" : "shared");
        writer.WriteElementString("d", "depth", DavName.Dav, held.Scope.Infinite ? "infinity" : "0");
        if (held.Holder.Owner is { } owner)
        {
            writer.WriteStartElement("d", "owner", DavName.Dav);
            writer.WriteRaw(owner);
            writer.WriteEndElement();
        }
        writer.WriteElementString("d", "timeout", DavName.Dav, TimeoutOf(held, now));
        writer.WriteStartElement("d", "locktoken", DavName.Dav);
        writer.WriteElementString("d", "href", DavName.Dav, held.Token);
        writer.WriteEndElement();
        writer.WriteStartElement("d", "lockroot", DavName.Dav);
        writer.WriteElementString("d", "href", DavName.Dav, rootHref);
        writer.WriteEndElement();
        writer.WriteEndElement();
    }

    /// <summary>A LOCK's answer: <c>prop</c> holding the <c>lockdiscovery</c> of <paramref name="held"/>.</summary>
    public static string Discovery(DavLock held, string rootHref, DateTimeOffset now)
    {
        var text = new StringBuilder();
        using (var writer = XmlWriter.Create(text, new XmlWriterSettings { Indent = false }))
        {
            writer.WriteStartDocument();
            writer.WriteStartElement("d", "prop", DavName.Dav);
            writer.WriteStartElement("d", "lockdiscovery", DavName.Dav);
            WriteActive(writer, held, rootHref, now);
            writer.WriteEndElement();
            writer.WriteEndElement();
        }
        // The writer names the text's own encoding (UTF-16); the answer is sent as UTF-8.
        return text.ToString().Replace("encoding=\"utf-16\"", "encoding=\"utf-8\"", StringComparison.Ordinal);
    }

    /// <summary>An RFC 4918 error body (§16): <paramref name="status"/> with <c>&lt;d:condition/&gt;</c>.</summary>
    public static async Task ErrorAsync(HttpContext context, int status, string condition)
    {
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/xml; charset=utf-8";
        await context.Response.WriteAsync(
            $"<?xml version=\"1.0\" encoding=\"utf-8\"?><d:error xmlns:d=\"DAV:\"><d:{condition}/></d:error>",
            context.RequestAborted
        );
    }

    /// <summary>The seconds the lock has left, as <c>Second-n</c>.</summary>
    private static string TimeoutOf(DavLock held, DateTimeOffset now)
    {
        var left = Math.Max(0, (long)Math.Ceiling((held.Expires - now).TotalSeconds));
        return "Second-" + left.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary><c>&lt;d:outer&gt;&lt;d:inner/&gt;&lt;/d:outer&gt;</c>.</summary>
    private static void WriteWrapped(XmlWriter writer, string outer, string inner)
    {
        writer.WriteStartElement("d", outer, DavName.Dav);
        writer.WriteElementString("d", inner, DavName.Dav, null);
        writer.WriteEndElement();
    }
}
