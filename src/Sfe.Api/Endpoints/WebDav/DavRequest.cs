using Otools.Net.Sfe.Api.Endpoints.FileManagement;
using Otools.Net.Sfe.Core.Files;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>A WebDAV request that writes in a space: what each method's handler works from.</summary>
/// <param name="Context">The request.</param>
/// <param name="Services">The route's services.</param>
/// <param name="Space">The space, the request's access in it.</param>
/// <param name="Segments">The names below the space's top, decoded.</param>
internal sealed record DavRequest(
    HttpContext Context,
    DavServices Services,
    DavSpace Space,
    IReadOnlyList<string> Segments
)
{
    /// <summary>The request's method.</summary>
    public string Method => Context.Request.Method;

    /// <summary>Stops when the client goes.</summary>
    public CancellationToken Aborted => Context.RequestAborted;

    /// <summary>Who the request acts as, for the log and the trash.</summary>
    public FileActor Actor => FileEndpoints.Actor(Space.State);

    /// <summary>A service of the space.</summary>
    public T Get<T>()
        where T : notnull => Space.Services.GetRequiredService<T>();

    /// <summary>The href of <paramref name="segments"/> in the space.</summary>
    public string Href(IReadOnlyList<string> segments, bool folder) =>
        DavHrefs.Of(Context).Item(Space.Tenant.Slug, segments, folder);
}
