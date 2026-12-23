namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>What a PROPFIND asks for (RFC 4918, §9.1).</summary>
public enum DavPropfindMode
{
    /// <summary>
    /// Every property SFE gives, and those of <see cref="DavPropfind.Names"/> besides (<c>include</c>).
    /// </summary>
    AllProp,

    /// <summary>The names of the properties each item has, without their values.</summary>
    PropName,

    /// <summary>The properties of <see cref="DavPropfind.Names"/> only.</summary>
    Prop,
}
