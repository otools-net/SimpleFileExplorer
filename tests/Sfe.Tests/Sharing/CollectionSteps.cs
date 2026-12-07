using System.Net;
using System.Net.Http.Json;
using Otools.Net.Sfe.Api.Endpoints.Collections;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.Sharing;

/// <summary>An account's collections, changed through their routes, for the tests of links to collections.</summary>
public sealed class CollectionSteps(HttpClient client, CancellationToken cancellationToken)
{
    private const string Url = $"{V1}/collections";

    /// <summary>Makes a collection holding <paramref name="paths"/>, in that order.</summary>
    public async Task<CollectionView> CreateAsync(string name, IReadOnlyList<string> paths, bool shared = false)
    {
        using var response = await client.PostAsJsonAsync(
            Url,
            new CollectionCreateInput(name, shared, paths),
            Json,
            cancellationToken
        );
        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode, await TextAsync(response));
        return (await response.Content.ReadFromJsonAsync<CollectionView>(Json, cancellationToken))!;
    }

    /// <summary>Puts files at the end of the collection.</summary>
    public Task AddAsync(int id, params string[] paths) =>
        SendOkAsync(
            client.PostAsJsonAsync($"{Url}/{id}/items", new CollectionItemsInput(paths), Json, cancellationToken)
        );

    /// <summary>Takes files out of the collection.</summary>
    public Task RemoveAsync(int id, params string[] paths) =>
        SendOkAsync(
            client.PostAsJsonAsync(
                $"{Url}/{id}/items/remove",
                new CollectionRemoveInput(paths),
                Json,
                cancellationToken
            )
        );

    /// <summary>Moves files before <paramref name="before"/> (null: to the end).</summary>
    public Task MoveAsync(int id, string? before, params string[] paths) =>
        SendOkAsync(
            client.PutAsJsonAsync($"{Url}/{id}/order", new CollectionItemsInput(paths, before), Json, cancellationToken)
        );

    /// <summary>Renames the collection.</summary>
    public Task RenameAsync(int id, string name) =>
        SendOkAsync(client.PutAsJsonAsync($"{Url}/{id}", new CollectionUpdateInput(name), Json, cancellationToken));

    /// <summary>Deletes the collection.</summary>
    public Task DeleteAsync(int id) => SendOkAsync(client.DeleteAsync($"{Url}/{id}", cancellationToken));

    private async Task SendOkAsync(Task<HttpResponseMessage> sending)
    {
        using var response = await sending;
        Assert.IsTrue(response.IsSuccessStatusCode, $"{response.StatusCode}: {await TextAsync(response)}");
    }

    private Task<string> TextAsync(HttpResponseMessage response) =>
        response.Content.ReadAsStringAsync(cancellationToken);
}
