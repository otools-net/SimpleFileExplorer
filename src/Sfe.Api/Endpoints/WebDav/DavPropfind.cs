namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>A PROPFIND's question: what kind of answer, and the properties named.</summary>
/// <param name="Mode">What kind of answer.</param>
/// <param name="Names">The properties named (<c>prop</c>, or <c>include</c> with <c>allprop</c>).</param>
public sealed record DavPropfind(DavPropfindMode Mode, IReadOnlyList<DavName> Names)
{
    /// <summary>An empty body: every property.</summary>
    public static DavPropfind All { get; } = new(DavPropfindMode.AllProp, []);
}
