using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Api.Endpoints.Webhooks;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Webhooks;
using Otools.Net.Sfe.Tests.Infrastructure;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.Webhooks;

/// <summary>
/// The webhooks' routes: the secret given once and never listed, addresses refused by the server's rules, the test
/// message signed as the Standard Webhooks specification says, a new secret signing at once.
/// </summary>
[TestClass]
public sealed class WebhookRouteTests : WebhookTestBase
{
    [TestMethod]
    public async Task TheSecretIsGivenOnceAndNeverListed()
    {
        var factory = Factory();
        var admin = await AdminAsync(factory);
        var created = await CreateAsync(admin);

        var listed = await admin.GetStringAsync(Hooks, Token);
        var deliveries = await admin.GetStringAsync($"{Hooks}/{created.Webhook.Id}/deliveries", Token);
        await using var db = Library.AccessContext();
        var row = await db.Webhooks.SingleAsync(Token);

        Assert.StartsWith(WebhookSecrets.Prefix, created.Secret);
        Assert.DoesNotContain(created.Secret[WebhookSecrets.Prefix.Length..], listed);
        Assert.DoesNotContain("secret", listed, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(created.Secret[WebhookSecrets.Prefix.Length..], deliveries);
        Assert.DoesNotContain(created.Secret[WebhookSecrets.Prefix.Length..], row.SecretProtected);
        var list = JsonSerializer.Deserialize<WebhookList>(listed, Json)!;
        Assert.AreEqual("Home", list.Webhooks.Single().Name);
        CollectionAssert.AreEqual(WebhookEvents.All.ToList(), list.Webhooks.Single().Events.ToList());
        Assert.AreEqual(ApiClients.AdminName, list.Webhooks.Single().CreatedBy);
        Assert.IsFalse(list.PlainHttp);
    }

    [TestMethod]
    public async Task TheTestMessageIsSignedAndANewSecretSignsAtOnce()
    {
        var factory = Factory();
        var admin = await AdminAsync(factory);
        var created = await CreateAsync(admin);
        var id = created.Webhook.Id;

        using (var test = await admin.PostAsync($"{Hooks}/{id}/test", null, Token))
            Assert.AreEqual(HttpStatusCode.Accepted, test.StatusCode);
        await UntilAsync(async () => (await DeliveriesAsync(admin, id)).Any(Delivered), "the test message");
        using var renewed = await admin.PostAsync($"{Hooks}/{id}/secret", null, Token);
        var secret = (await renewed.Content.ReadFromJsonAsync<WebhookSecret>(Json, Token))!.Secret;
        using (await admin.PostAsync($"{Hooks}/{id}/test", null, Token)) { }
        await UntilAsync(async () => (await DeliveriesAsync(admin, id)).Count(Delivered) == 2, "the second test");

        var (first, second) = (Receiver.Requests.First(), Receiver.Requests.Last());
        var delivery = (await DeliveriesAsync(admin, id)).Last();
        Assert.IsTrue(WebhookReceiver.Verify(first, created.Secret), "Signed with the secret given");
        Assert.IsFalse(WebhookReceiver.Verify(second, created.Secret), "The old secret no longer signs");
        Assert.IsTrue(WebhookReceiver.Verify(second, secret), "The new secret signs at once");
        Assert.AreEqual(delivery.MessageId, first.Headers["webhook-id"]);
        Assert.AreEqual("application/json; charset=utf-8", first.Headers["content-type"]);
        var age = DateTimeOffset.UtcNow - WebhookReceiver.TimeOf(first);
        Assert.IsTrue(age < TimeSpan.FromMinutes(1), $"Timestamp of now ({age})");
        using var body = JsonDocument.Parse(first.Body);
        Assert.AreEqual(WebhookEvents.Test, body.RootElement.GetProperty("type").GetString());
        Assert.IsFalse(string.IsNullOrEmpty(body.RootElement.GetProperty("space").GetString()));
    }

    [TestMethod]
    [DataRow("http://hooks.example.com/sfe", "https://")]
    [DataRow("https://127.0.0.1/sfe", "own computer")]
    [DataRow("https://192.168.1.20:8123/api/webhook/x", "own computer")]
    [DataRow("https://[::1]/sfe", "own computer")]
    [DataRow("https://user:pass@hooks.example.com/sfe", "name and password")]
    [DataRow("ftp://hooks.example.com/sfe", "https://")]
    [DataRow("hooks.example.com/sfe", "https://")]
    [DataRow("https://elsewhere.test/sfe", "don't let the server call")]
    public async Task AddressesTheRulesRefuseAreRefused(string url, string reason)
    {
        var factory = Factory(s => s["Sfe:Connections:AllowedHosts:0"] = "*.example.com");
        var admin = await AdminAsync(factory);

        var (status, body) = await PostAsync(admin, new WebhookInput(null, url, [WebhookEvents.FilesAdded], true));

        Assert.AreEqual(HttpStatusCode.BadRequest, status, body);
        Assert.Contains(reason, body);
    }

    [TestMethod]
    public async Task PlainHttpAndTheNetworkWhereTheServerMayCallIt()
    {
        var factory = Factory(s => s["Sfe:Connections:AllowPrivateAddresses"] = "true");
        var admin = await AdminAsync(factory);

        var created = await CreateAsync(admin, "http://192.168.1.20:8123/api/webhook/sfe");
        var list = await GetAsync<WebhookList>(admin, Hooks, Token);

        Assert.AreEqual("http://192.168.1.20:8123/api/webhook/sfe", created.Webhook.Url);
        Assert.IsTrue(list.PlainHttp);
    }

    [TestMethod]
    public async Task EventsMustBeKnownAndChosen()
    {
        var factory = Factory();
        var admin = await AdminAsync(factory);

        var (none, _) = await PostAsync(admin, new WebhookInput(null, "https://hooks.example.com/a", [], true));
        var (unknown, _) = await PostAsync(admin, new WebhookInput(null, "https://hooks.example.com/a", ["x"], true));
        var (test, _) = await PostAsync(
            admin,
            new WebhookInput(null, "https://hooks.example.com/a", [WebhookEvents.Test], true)
        );

        Assert.AreEqual(HttpStatusCode.BadRequest, none);
        Assert.AreEqual(HttpStatusCode.BadRequest, unknown);
        Assert.AreEqual(HttpStatusCode.BadRequest, test);
    }

    [TestMethod]
    public async Task ChangedAndRemovedOnlyInItsSpace()
    {
        var factory = Factory();
        var admin = await AdminAsync(factory);
        var created = await CreateAsync(admin);
        var id = created.Webhook.Id;
        var change = new WebhookInput("Renamed", "https://hooks.example.com/b", [WebhookEvents.TaskFailed], false);

        using var put = await admin.PutAsJsonAsync($"{Hooks}/{id}", change, Json, Token);
        var changed = (await put.Content.ReadFromJsonAsync<WebhookInfo>(Json, Token))!;
        using var missing = await admin.PutAsJsonAsync($"{Hooks}/{id + 99}", change, Json, Token);
        using var deleted = await admin.DeleteAsync($"{Hooks}/{id}", Token);
        using var again = await admin.DeleteAsync($"{Hooks}/{id}", Token);

        Assert.AreEqual(("Renamed", false), (changed.Name, changed.Enabled));
        CollectionAssert.AreEqual(new[] { WebhookEvents.TaskFailed }, changed.Events.ToArray());
        Assert.AreEqual(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.AreEqual(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, again.StatusCode);
    }

    [TestMethod]
    public async Task VisitorsAndAccountsWithoutTheRightAreRefused()
    {
        var factory = Factory();
        var admin = await AdminAsync(factory);
        var users = await GroupAsync(admin, BuiltInGroup.Users, Token);
        await CreateUserAsync(admin, "bob", [users.Id], Token);
        var bob = Keep(await ApiClients.SignInAsync(factory, "bob", "bob-password", Token));
        var visitor = Keep(ApiClients.Create(factory));

        using var asBob = await bob.GetAsync(Hooks, Token);
        using var asVisitor = await visitor.GetAsync(Hooks, Token);

        Assert.AreEqual(HttpStatusCode.Forbidden, asBob.StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, asVisitor.StatusCode);
    }

    private static bool Delivered(WebhookDeliveryInfo delivery) => delivery.State == WebhookDeliveryState.Delivered;
}
