namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>A property's name: its XML namespace and local name.</summary>
public readonly record struct DavName(string Namespace, string Local)
{
    /// <summary>WebDAV's own namespace.</summary>
    public const string Dav = "DAV:";

    /// <summary>The namespace of the properties Windows' WebClient asks for (<c>Win32FileAttributes</c>…).</summary>
    public const string Microsoft = "urn:schemas-microsoft-com:";

    /// <summary>A property of WebDAV's own namespace.</summary>
    public static DavName OfDav(string local) => new(Dav, local);
}
