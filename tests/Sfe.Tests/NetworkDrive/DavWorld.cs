using Microsoft.AspNetCore.Mvc.Testing;

namespace Otools.Net.Sfe.Tests.NetworkDrive;

/// <summary>
/// A server of the tests, its administrator, the first space's slug and a token of the administrator.
/// </summary>
public sealed record DavWorld(
    WebApplicationFactory<Program> Factory,
    HttpClient Admin,
    int AdminId,
    string Slug,
    string Secret
)
{
    /// <summary>The address of a path of the first space.</summary>
    public string At(string path = "") => $"/dav/{Slug}/{path}";
}
