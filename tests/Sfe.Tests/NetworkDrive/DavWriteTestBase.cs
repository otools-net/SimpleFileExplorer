using System.Net;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Tenancy;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Files.TrashBin;
using Otools.Net.Sfe.Core.Tagging;

namespace Otools.Net.Sfe.Tests.NetworkDrive;

/// <summary>
/// What the tests of the network drive's writes share: requests of any method, the space's own services (tags, the
/// trash), and the tags of a file.
/// </summary>
public abstract class DavWriteTestBase : DavTestBase
{
    /// <summary>A request of <paramref name="method"/> with a body and headers.</summary>
    protected async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        string method,
        string url,
        HttpContent? body = null,
        params (string Name, string Value)[] headers
    )
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), url) { Content = body };
        foreach (var (name, value) in headers)
            request.Headers.TryAddWithoutValidation(name, value);
        return Keep(await client.SendAsync(request, Token));
    }

    /// <summary>A PUT of <paramref name="text"/> answering <paramref name="expected"/>.</summary>
    protected async Task<HttpResponseMessage> PutAsync(
        HttpClient client,
        string url,
        string text,
        HttpStatusCode expected,
        params (string Name, string Value)[] headers
    )
    {
        var response = await SendAsync(client, "PUT", url, new StringContent(text, Encoding.UTF8), headers);
        Assert.AreEqual(expected, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
        return response;
    }

    /// <summary>A MOVE or COPY to <paramref name="destination"/> (a path of the first space).</summary>
    protected Task<HttpResponseMessage> TransferAsync(
        HttpClient client,
        DavWorld world,
        string method,
        string path,
        string destination,
        params (string Name, string Value)[] headers
    ) =>
        SendAsync(
            client,
            method,
            world.At(path),
            null,
            [("Destination", "http://localhost" + world.At(destination)), .. headers]
        );

    /// <summary>The first space's own services.</summary>
    protected async Task<IServiceProvider> SpaceAsync(DavWorld world)
    {
        var accounts = world.Factory.Services.GetRequiredService<AccessService>();
        var tenant = (await accounts.GetTenantsAsync(Token)).Single(t => t.IsDefault).Id;
        var registry = world.Factory.Services.GetRequiredService<TenantRegistry>();
        return (await registry.GetAsync(tenant, Token))!.Services;
    }

    /// <summary>A new tag put on <paramref name="path"/>: its id.</summary>
    protected async Task<int> TagAsync(DavWorld world, string path, string name = "Kept")
    {
        var tags = (await SpaceAsync(world)).GetRequiredService<TagService>();
        var tag = (await tags.CreateAsync(new TagInput(name), Token)).Tag!.Id;
        var (tagged, _) = await tags.ChangeFileTagsAsync(new FileTagChange([path], Add: [tag]), Token);
        Assert.IsNotNull(tagged);
        return tag;
    }

    /// <summary>The ids of the tags of <paramref name="path"/>.</summary>
    protected async Task<int[]> TagsOfAsync(DavWorld world, string path)
    {
        var tags = (await SpaceAsync(world)).GetRequiredService<TagService>();
        return (await tags.GetFileTagsAsync(path, Token))?.Tags.Select(t => t.Id).ToArray() ?? [];
    }

    /// <summary>The previous versions of <paramref name="path"/>, newest first.</summary>
    protected async Task<IReadOnlyList<TrashItem>> VersionsAsync(DavWorld world, string path) =>
        await (await SpaceAsync(world)).GetRequiredService<PreviousVersions>().ListAsync(path, Token);
}
