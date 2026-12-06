using System.Net;
using System.Net.Http.Json;
using Otools.Net.Sfe.Api.Endpoints.Sharing;
using Otools.Net.Sfe.Core.Access.Sharing;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.Sharing;

/// <summary>The owner's routes of public shares, called by one account's client and checked for their status.</summary>
internal sealed class ShareClient(HttpClient client, CancellationToken cancellationToken)
{
    public const string Mine = $"{V1}/me/shares";

    /// <summary>Makes a share, expecting 201.</summary>
    public async Task<PublicShareInfo> CreateAsync(PublicShareInput input)
    {
        using var response = await client.PostAsJsonAsync(Mine, input, Json, cancellationToken);
        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode, await TextAsync(response));
        return (await response.Content.ReadFromJsonAsync<PublicShareInfo>(Json, cancellationToken))!;
    }

    /// <summary>Asks to make a share; answers the status and the problem's text.</summary>
    public async Task<(HttpStatusCode Status, string Body)> TryCreateAsync(PublicShareInput input)
    {
        using var response = await client.PostAsJsonAsync(Mine, input, Json, cancellationToken);
        return (response.StatusCode, await TextAsync(response));
    }

    /// <summary>Changes a share; answers the status and the body.</summary>
    public async Task<(HttpStatusCode Status, string Body)> ChangeAsync(long id, PublicShareUpdate update)
    {
        using var response = await client.PatchAsJsonAsync($"{Mine}/{id}", update, Json, cancellationToken);
        return (response.StatusCode, await TextAsync(response));
    }

    /// <summary>Ends a share; answers the status.</summary>
    public async Task<HttpStatusCode> EndAsync(long id)
    {
        using var response = await client.DeleteAsync($"{Mine}/{id}", cancellationToken);
        return response.StatusCode;
    }

    /// <summary>The account's first page of shares.</summary>
    public Task<PublicSharePage> ListAsync() => GetAsync<PublicSharePage>(client, Mine, cancellationToken);

    /// <summary>One share with its items.</summary>
    public Task<PublicShareDetail> GetAsync(long id) =>
        GetAsync<PublicShareDetail>(client, $"{Mine}/{id}", cancellationToken);

    private Task<string> TextAsync(HttpResponseMessage response) =>
        response.Content.ReadAsStringAsync(cancellationToken);
}
