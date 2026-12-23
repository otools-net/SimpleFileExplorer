using System.Net;
using System.Net.Http.Json;
using Otools.Net.Sfe.Api.Endpoints.Sharing;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.Sharing;

/// <summary>
/// A visitor without an account using the guests' routes of public shares (it keeps its pass cookies).
/// </summary>
public sealed class GuestClient(HttpClient client, CancellationToken cancellationToken)
{
    private const string Shared = $"{V1}/shared";

    /// <summary>The client itself.</summary>
    public HttpClient Http => client;

    /// <summary>Opens a share; the whole answer.</summary>
    public Task<HttpResponseMessage> OpenAsync(string? token, string? password = null) =>
        client.PostAsJsonAsync(
            $"{Shared}/open",
            new SharedOpenInput { Token = token, Password = password },
            Json,
            cancellationToken
        );

    /// <summary>Opens a share, expecting it to open.</summary>
    public async Task<SharedSummary> OpenOkAsync(string token, string? password = null)
    {
        using var response = await OpenAsync(token, password);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await TextAsync(response));
        var opened = (await response.Content.ReadFromJsonAsync<SharedOpened>(Json, cancellationToken))!;
        Assert.IsFalse(opened.NeedsPassword);
        return opened.Share!;
    }

    /// <summary>A GET of a share's route (<c>shared/{id}/…</c>); the whole answer.</summary>
    public Task<HttpResponseMessage> GetAsync(long id, string route = "") =>
        client.GetAsync($"{Shared}/{id}{route}", cancellationToken);

    /// <summary>The status of a GET of a share's route.</summary>
    public async Task<HttpStatusCode> StatusAsync(long id, string route = "")
    {
        using var response = await GetAsync(id, route);
        return response.StatusCode;
    }

    /// <summary>A page of the share, expecting 200.</summary>
    public async Task<SharedItemPage> ItemsAsync(long id, string? path = null, int from = 0)
    {
        using var response = await GetAsync(id, $"/items?path={Uri.EscapeDataString(path ?? "")}&from={from}");
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await TextAsync(response));
        return (await response.Content.ReadFromJsonAsync<SharedItemPage>(Json, cancellationToken))!;
    }

    /// <summary>Starts sending a file through a drop link; the whole answer.</summary>
    public Task<HttpResponseMessage> StartDropAsync(long id, string name, long size) =>
        client.PostAsJsonAsync(
            $"{Shared}/{id}/uploads",
            new SharedDropStart { Name = name, Size = size },
            Json,
            cancellationToken
        );

    /// <summary>Starts sending a file through a drop link, expecting 201.</summary>
    public async Task<SharedUpload> StartDropOkAsync(long id, string name, long size)
    {
        using var response = await StartDropAsync(id, name, size);
        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode, await TextAsync(response));
        return (await response.Content.ReadFromJsonAsync<SharedUpload>(Json, cancellationToken))!;
    }

    /// <summary>Sends a chunk of a file at <paramref name="offset"/>; the whole answer.</summary>
    public Task<HttpResponseMessage> ChunkAsync(long id, string upload, long offset, byte[] bytes) =>
        client.PutAsync(
            $"{Shared}/{id}/uploads/{upload}?offset={offset}",
            new ByteArrayContent(bytes),
            cancellationToken
        );

    /// <summary>Finishes a file sent through a drop link; the whole answer.</summary>
    public Task<HttpResponseMessage> FinishDropAsync(long id, string upload) =>
        client.PostAsync($"{Shared}/{id}/uploads/{upload}/finish", null, cancellationToken);

    /// <summary>Cancels a file being sent through a drop link; the status.</summary>
    public async Task<HttpStatusCode> CancelDropAsync(long id, string upload)
    {
        using var response = await client.DeleteAsync($"{Shared}/{id}/uploads/{upload}", cancellationToken);
        return response.StatusCode;
    }

    /// <summary>Sends a whole file through a drop link in one chunk; the finish's answer, as status and body.</summary>
    public async Task<(HttpStatusCode Status, string Body)> SendAsync(long id, string name, byte[] bytes)
    {
        var upload = await StartDropOkAsync(id, name, bytes.Length);
        if (bytes.Length > 0)
        {
            using var chunk = await ChunkAsync(id, upload.Id, 0, bytes);
            Assert.AreEqual(HttpStatusCode.OK, chunk.StatusCode, await TextAsync(chunk));
        }
        using var finish = await FinishDropAsync(id, upload.Id);
        return (finish.StatusCode, await TextAsync(finish));
    }

    /// <summary>The route that serves a file of the share.</summary>
    public static string Raw(string path, bool download = false) =>
        $"/raw?path={Uri.EscapeDataString(path)}" + (download ? "&download=true" : "");

    /// <summary>The body of an answer, as text.</summary>
    public Task<string> TextAsync(HttpResponseMessage response) =>
        response.Content.ReadAsStringAsync(cancellationToken);
}
