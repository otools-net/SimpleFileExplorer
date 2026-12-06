using System.Globalization;
using System.Text;
using System.Xml;
using Otools.Net.Sfe.Api.Endpoints.FileManagement;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// PROPPATCH (RFC 4918, §9.2; agents/docs/features/webdav-server.md, §3): only an item's dates are kept, since SFE
/// stores no property of its own. <c>getlastmodified</c> and <c>Win32LastModifiedTime</c> set when it was written (an
/// exception to the RFC, which calls the first protected: sync apps set it), <c>Win32CreationTime</c> when it was
/// made; <c>Win32LastAccessTime</c> and <c>Win32FileAttributes</c> are answered 200 and ignored (Windows reports a
/// failed copy otherwise). Any other property 403, and then nothing is done (the others 424), as the RFC says.
/// </summary>
internal static class DavProppatch
{
    private static readonly DavName AccessTime = new(DavName.Microsoft, "Win32LastAccessTime");

    private enum Kind
    {
        Modified,
        Created,
        Ignored,
        Refused,
        Unreadable,
    }

    /// <summary>Answers a PROPPATCH.</summary>
    public static async Task HandleAsync(DavRequest request)
    {
        var context = request.Context;
        var (space, serverFiles) = (request.Space, request.Services.ServerFiles);
        if (DavPlaces.Find(space, request.Segments, serverFiles) is not { } place)
        {
            await DavAnswers.TextAsync(context, StatusCodes.Status404NotFound, DavAnswers.Missing);
            return;
        }
        if (
            FileEndpoints.ProtectedFromWrites(place.Info.FullName, serverFiles, space.Work)
            || !place.Access.Has(Rights.UploadFiles)
        )
        {
            await DavRights.RefuseAsync(request, "change this");
            return;
        }
        var body = await DavBodies.ReadAsync(context.Request, DavBodies.MaxPropfindBytes, request.Aborted);
        if (body is null)
        {
            await DavAnswers.TextAsync(context, StatusCodes.Status413PayloadTooLarge, "The request is too large.");
            return;
        }
        if (DavPatchBodies.Parse(body) is not { } patches)
        {
            await DavAnswers.TextAsync(context, StatusCodes.Status400BadRequest, "The request's XML is not valid.");
            return;
        }
        var kinds = patches.Select(KindOf).ToList();
        var applies = kinds.All(kind => kind is Kind.Modified or Kind.Created or Kind.Ignored);
        if (applies)
            await ApplyAsync(request, place, patches, kinds);
        await AnswerAsync(request, place, patches, kinds, applies);
    }

    private static Kind KindOf(DavPatch patch)
    {
        var name = patch.Name;
        var written = name == DavProperties.LastModified || name == DavProperties.Win32Modified;
        var known = written || name == DavProperties.Win32Created;
        if (name == AccessTime || name == DavProperties.Win32Attributes || (known && patch.Value is null))
            return Kind.Ignored;
        if (!known)
            return Kind.Refused;
        if (!DateOf(patch.Value!).HasValue)
            return Kind.Unreadable;
        return written ? Kind.Modified : Kind.Created;
    }

    private static async Task ApplyAsync(
        DavRequest request,
        DavPlace place,
        IReadOnlyList<DavPatch> patches,
        List<Kind> kinds
    )
    {
        var info = place.Info;
        for (var i = 0; i < patches.Count; i++)
        {
            if (kinds[i] == Kind.Modified)
                info.LastWriteTimeUtc = DateOf(patches[i].Value!)!.Value.UtcDateTime;
            else if (kinds[i] == Kind.Created)
                info.CreationTimeUtc = DateOf(patches[i].Value!)!.Value.UtcDateTime;
        }
        if (!kinds.Contains(Kind.Modified))
            return;
        if (place.Info is FileInfo)
            await request.Get<DirectoryIndexer>().RefreshFileAsync(info.FullName, CancellationToken.None);
        request
            .Get<LibraryBrowser>()
            .Invalidate(Path.GetDirectoryName(info.FullName.TrimEnd(Path.DirectorySeparatorChar))!);
    }

    /// <summary>A date as clients send it: RFC 1123 (<c>getlastmodified</c>'s form) or ISO 8601.</summary>
    private static DateTimeOffset? DateOf(string value) =>
        DateTimeOffset.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var date
        ) && date.Year is > 1601 and < 9999
            ? date
            : null;

    private static async Task AnswerAsync(
        DavRequest request,
        DavPlace place,
        IReadOnlyList<DavPatch> patches,
        List<Kind> kinds,
        bool applied
    )
    {
        using var buffer = new MemoryStream();
        using (var writer = XmlWriter.Create(buffer, new XmlWriterSettings { Encoding = new UTF8Encoding(false) }))
        {
            writer.WriteStartElement("d", "multistatus", DavName.Dav);
            writer.WriteStartElement("d", "response", DavName.Dav);
            writer.WriteElementString("d", "href", DavName.Dav, request.Href(request.Segments, place.IsFolder));
            for (var i = 0; i < patches.Count; i++)
                WritePropstat(writer, patches[i].Name, StatusOf(kinds[i], applied));
            writer.WriteEndElement();
            writer.WriteEndElement();
        }
        var context = request.Context;
        context.Response.StatusCode = StatusCodes.Status207MultiStatus;
        context.Response.ContentType = "application/xml; charset=utf-8";
        await context.Response.Body.WriteAsync(buffer.ToArray(), request.Aborted);
    }

    private static string StatusOf(Kind kind, bool applied) =>
        kind switch
        {
            Kind.Refused => "403 Forbidden",
            Kind.Unreadable => "409 Conflict",
            _ when !applied => "424 Failed Dependency",
            _ => "200 OK",
        };

    private static void WritePropstat(XmlWriter writer, DavName name, string status)
    {
        writer.WriteStartElement("d", "propstat", DavName.Dav);
        writer.WriteStartElement("d", "prop", DavName.Dav);
        if (name.Namespace == DavName.Dav)
            writer.WriteElementString("d", name.Local, DavName.Dav, "");
        else if (name.Namespace.Length == 0)
            writer.WriteElementString(name.Local, "");
        else
            writer.WriteElementString("x", name.Local, name.Namespace, "");
        writer.WriteEndElement();
        writer.WriteElementString("d", "status", DavName.Dav, "HTTP/1.1 " + status);
        writer.WriteEndElement();
    }
}
