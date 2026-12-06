using System.Globalization;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// The properties SFE gives (agents/docs/features/webdav-server.md, §3): RFC 4918's live properties read from the
/// disk, the volume's quota (RFC 4331, asked by name only, on folders) and the attributes and dates Windows' WebClient
/// asks for. Nothing else is stored, so any other name is missing (a 404 <c>propstat</c>).
/// </summary>
public static class DavProperties
{
    /// <summary><c>displayname</c>: the item's name.</summary>
    public static readonly DavName DisplayName = DavName.OfDav("displayname");

    /// <summary><c>resourcetype</c>: a collection, or nothing for a file.</summary>
    public static readonly DavName ResourceType = DavName.OfDav("resourcetype");

    /// <summary><c>getcontentlength</c>: a file's size.</summary>
    public static readonly DavName ContentLength = DavName.OfDav("getcontentlength");

    /// <summary><c>getlastmodified</c>: when it was last written.</summary>
    public static readonly DavName LastModified = DavName.OfDav("getlastmodified");

    /// <summary><c>creationdate</c>: when it was made, where the system keeps it.</summary>
    public static readonly DavName CreationDate = DavName.OfDav("creationdate");

    /// <summary><c>getetag</c>: a file's ETag.</summary>
    public static readonly DavName ETag = DavName.OfDav("getetag");

    /// <summary><c>getcontenttype</c>: a file's type, by its name.</summary>
    public static readonly DavName ContentType = DavName.OfDav("getcontenttype");

    /// <summary><c>quota-used-bytes</c>: the folder's volume, used.</summary>
    public static readonly DavName QuotaUsed = DavName.OfDav("quota-used-bytes");

    /// <summary><c>quota-available-bytes</c>: the folder's volume, still writable.</summary>
    public static readonly DavName QuotaAvailable = DavName.OfDav("quota-available-bytes");

    /// <summary>Windows' attributes: the hidden and read-only bits, in hexadecimal.</summary>
    public static readonly DavName Win32Attributes = new(DavName.Microsoft, "Win32FileAttributes");

    /// <summary>Windows' creation date.</summary>
    public static readonly DavName Win32Created = new(DavName.Microsoft, "Win32CreationTime");

    /// <summary>Windows' last write date.</summary>
    public static readonly DavName Win32Modified = new(DavName.Microsoft, "Win32LastModifiedTime");

    /// <summary><c>supportedlock</c>: the locks an item takes (exclusive and shared write locks).</summary>
    public static readonly DavName SupportedLock = DavName.OfDav("supportedlock");

    /// <summary><c>lockdiscovery</c>: the locks an item has now.</summary>
    public static readonly DavName LockDiscovery = DavName.OfDav("lockdiscovery");

    /// <summary>What <c>allprop</c> and <c>propname</c> give, where it applies.</summary>
    public static readonly IReadOnlyList<DavName> Usual =
    [
        DisplayName,
        ResourceType,
        ContentLength,
        LastModified,
        CreationDate,
        ETag,
        ContentType,
        SupportedLock,
        LockDiscovery,
    ];

    /// <summary>A property whose value is XML that the answer's writer writes (<see cref="Value"/> gives "").</summary>
    public static bool IsStructured(DavName name) =>
        name == ResourceType || name == SupportedLock || name == LockDiscovery;

    /// <summary>The names a PROPFIND's answer gives for <paramref name="entry"/>.</summary>
    public static IEnumerable<DavName> Asked(DavEntry entry, DavPropfind ask, DavQuota? quota) =>
        ask.Mode switch
        {
            DavPropfindMode.Prop => ask.Names.Distinct(),
            DavPropfindMode.PropName => Usual.Where(name => Value(entry, name, quota) is not null),
            _ => Usual.Where(name => Value(entry, name, quota) is not null).Concat(ask.Names).Distinct(),
        };

    /// <summary>
    /// The value of <paramref name="name"/> for <paramref name="entry"/> as text (a collection's
    /// <c>resourcetype</c> is written by the caller); null when the item has no such property.
    /// </summary>
    public static string? Value(DavEntry entry, DavName name, DavQuota? quota)
    {
        if (name.Namespace == DavName.Microsoft)
            return WindowsValue(entry, name.Local);
        if (name.Namespace != DavName.Dav)
            return null;
        var disk = entry.Disk;
        return name.Local switch
        {
            "displayname" => entry.Name,
            "resourcetype" => "",
            "getcontentlength" => entry.Length?.ToString(CultureInfo.InvariantCulture),
            "getlastmodified" => disk is null ? null : HttpDate(disk.LastWriteTimeUtc),
            "creationdate" => disk?.CreationTimeUtc.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
            "getetag" => entry.ETag,
            "getcontenttype" => entry.ContentType,
            "quota-used-bytes" => QuotaOf(entry, quota)?.Used.ToString(CultureInfo.InvariantCulture),
            "quota-available-bytes" => QuotaOf(entry, quota)?.Available.ToString(CultureInfo.InvariantCulture),
            // Items of a space take locks; the server's root and the spaces it lists don't.
            "supportedlock" or "lockdiscovery" => entry.Path is null ? null : "",
            _ => null,
        };
    }

    /// <summary>The quota of a folder of the disk; none for a file, a space listed by the root or the root.</summary>
    private static DavQuota? QuotaOf(DavEntry entry, DavQuota? quota) =>
        entry is { IsFolder: true, Disk: not null } ? quota : null;

    private static string? WindowsValue(DavEntry entry, string local)
    {
        if (entry.Disk is not { } disk)
            return null;
        return local switch
        {
            "Win32FileAttributes" => (
                (int)(disk.Attributes & (FileAttributes.Hidden | FileAttributes.ReadOnly))
            ).ToString("X8", CultureInfo.InvariantCulture),
            "Win32CreationTime" => HttpDate(disk.CreationTimeUtc),
            "Win32LastModifiedTime" => HttpDate(disk.LastWriteTimeUtc),
            _ => null,
        };
    }

    private static string HttpDate(DateTime utc) => utc.ToString("R", CultureInfo.InvariantCulture);
}
