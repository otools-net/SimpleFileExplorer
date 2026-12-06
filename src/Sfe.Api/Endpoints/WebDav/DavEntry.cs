using System.Globalization;
using System.Xml;
using Otools.Net.Sfe.Api.Endpoints.Browsing;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>One item of a PROPFIND's answer, with what its properties are read from.</summary>
/// <param name="Href">Its address.</param>
/// <param name="Name">Its name (<c>displayname</c>).</param>
/// <param name="IsFolder">A folder, a space or the server's root (else a file).</param>
/// <param name="Disk">The file or folder on the disk; null for the server's root and a space seen from it.</param>
/// <param name="Path">Its path below the space's top, which its locks are kept by; null off the disk.</param>
public sealed record DavEntry(string Href, string Name, bool IsFolder, FileSystemInfo? Disk, string? Path = null)
{
    /// <summary>A collection that isn't on the disk: the server's root, a space listed by it.</summary>
    public static DavEntry Collection(string href, string name) => new(href, name, true, null);

    /// <summary>A file or folder of a space.</summary>
    public static DavEntry Of(string href, FileSystemInfo info, string? path = null) =>
        new(href, XmlSafe(info.Name), info is DirectoryInfo, info, path);

    /// <summary>A name as XML can hold it: a character XML refuses (a control character) becomes U+FFFD.</summary>
    private static string XmlSafe(string name) =>
        name.All(c => XmlConvert.IsXmlChar(c) || char.IsSurrogate(c))
            ? name
            : string.Concat(name.Select(c => XmlConvert.IsXmlChar(c) || char.IsSurrogate(c) ? c : '�'));

    /// <summary>A file's size; null for a folder.</summary>
    public long? Length => Disk is FileInfo file ? file.Length : null;

    /// <summary>
    /// A file's strong ETag, <c>"&lt;size&gt;-&lt;last write ticks&gt;"</c> in hexadecimal: it changes whenever the
    /// content is replaced; null for a folder.
    /// </summary>
    public string? ETag => Disk is FileInfo file ? ETagOf(file) : null;

    /// <summary>The ETag of <paramref name="file"/> (<see cref="ETag"/>).</summary>
    public static string ETagOf(FileInfo file) =>
        string.Create(CultureInfo.InvariantCulture, $"\"{file.Length:x}-{file.LastWriteTimeUtc.Ticks:x}\"");

    /// <summary>A file's type by its name, as SFE serves it; null for a folder.</summary>
    public string? ContentType => Disk is FileInfo file ? LibraryEndpoints.ContentTypeOf(file.Name) : null;
}
