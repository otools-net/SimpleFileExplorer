using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Otools.Net.Sfe.Api.Endpoints.SyncJobs;
using Otools.Net.Sfe.Core.Sync.Jobs;

namespace Otools.Net.Sfe.Tests.Infrastructure;

/// <summary>A sync job's routes as a test drives them: saved, run to their end, their dry run read.</summary>
public sealed class SyncJobsApi(HttpClient client, CancellationToken cancel)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public Task<HttpResponseMessage> SaveAsync(SyncJobInput input) =>
        client.PostAsJsonAsync($"{ApiPaths.V1}/sync-jobs", input, Json, cancel);

    public Task<HttpResponseMessage> UpdateAsync(int id, SyncJobInput input) =>
        client.PutAsJsonAsync($"{ApiPaths.V1}/sync-jobs/{id}", input, Json, cancel);

    public async Task<SyncJobView> CreateAsync(SyncJobInput input)
    {
        using var response = await SaveAsync(input);
        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode, await response.Content.ReadAsStringAsync(cancel));
        return (await response.Content.ReadFromJsonAsync<SyncJobView>(Json, cancel))!;
    }

    /// <summary>A run started (with <paramref name="query"/>, e.g. <c>dryRun=true</c>) and waited for.</summary>
    public async Task<SyncJobView> RunToEndAsync(int id, string query = "")
    {
        var address = $"{ApiPaths.V1}/sync-jobs/{id}/run" + (query.Length > 0 ? "?" + query : "");
        using var response = await client.PostAsync(address, null, cancel);
        Assert.AreEqual(HttpStatusCode.Accepted, response.StatusCode, await response.Content.ReadAsStringAsync(cancel));
        return await EndedAsync(id);
    }

    public async Task<SyncJobView> EndedAsync(int id)
    {
        var until = DateTime.UtcNow.AddSeconds(30);
        while (true)
        {
            var job = (await client.GetFromJsonAsync<SyncJobView>($"{ApiPaths.V1}/sync-jobs/{id}", Json, cancel))!;
            if (job.Run is null)
                return job;
            Assert.IsLessThan(until, DateTime.UtcNow, "The run did not end");
            await Task.Delay(50, cancel);
        }
    }

    public Task<HttpResponseMessage> DryRunAsync(int id, string query = "") =>
        client.GetAsync($"{ApiPaths.V1}/sync-jobs/{id}/dry-run" + (query.Length > 0 ? "?" + query : ""), cancel);

    public async Task<SyncDryRunPage> DryRunPageAsync(int id, string query = "")
    {
        using var response = await DryRunAsync(id, query);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(cancel));
        return (await response.Content.ReadFromJsonAsync<SyncDryRunPage>(Json, cancel))!;
    }
}
