namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>What a PROPFIND asks for (RFC 4918, §9.1).</summary>
public enum DavPropfindMode
{
    /// <summary>Every property SFE gives, and those of <see cref="DavPropfind.Names"/> besides (<c>include</c>).</summary>
    AllProp,

    /// <summary>The names of the properties each item has, without their values.</summary>
    PropName,

    /// <summary>The properties of <see cref="DavPropfind.Names"/> only.</summary>
    Prop,
}

/// <summary>A PROPFIND's question: what kind of answer, and the properties named.</summary>
/// <param name="Mode">What kind of answer.</param>
/// <param name="Names">The properties named (<c>prop</c>, or <c>include</c> with <c>allprop</c>).</param>
public sealed record DavPropfind(DavPropfindMode Mode, IReadOnlyList<DavName> Names)
{
    /// <summary>An empty body: every property.</summary>
    public static DavPropfind All { get; } = new(DavPropfindMode.AllProp, []);
}
