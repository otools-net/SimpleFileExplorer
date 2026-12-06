using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// A space a WebDAV request works in: named by its address, running, with WebDAV on, and the request's access in it
/// now (<see cref="CurrentAccess"/>, told the space first).
/// </summary>
/// <param name="Tenant">The space.</param>
/// <param name="State">The request's account and rights there (the token's limits applied).</param>
/// <param name="Services">The space's own services (its paths, browser, work folder).</param>
public sealed record DavSpace(TenantInfo Tenant, AccessState State, IServiceProvider Services)
{
    /// <summary>The space's paths.</summary>
    public LibraryPaths Paths => Services.GetRequiredService<LibraryPaths>();

    /// <summary>The space's listings.</summary>
    public LibraryBrowser Browser => Services.GetRequiredService<LibraryBrowser>();

    /// <summary>The space's work folder (never served).</summary>
    public WorkFolder Work => Services.GetRequiredService<WorkFolder>();

    /// <summary>The space's settings now.</summary>
    public SfeOptions Options => Services.GetRequiredService<IOptionsMonitor<SfeOptions>>().CurrentValue;
}
