using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Webhooks;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Webhooks;

/// <summary>
/// Sending, with the clock moved by hand (the server's worker taken out): retries after the waits of the timings,
/// given up after the last; a webhook turned off after failures in a row or a 410; redirects never followed; refused
/// statuses not retried; an address leading to the server's own computer refused when connecting; the messages
/// kept bounded.
/// </summary>
[TestClass]
public sealed class WebhookDeliveryTests : WebhookTestBase
{
    private SettableTime _clock = null!;
    private WebhookOutbox _outbox = null!;
    private WebhookDispatcher _dispatcher = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _admin = null!;

    private async Task StartAsync(OutboundPolicy? policy = null)
    {
        _factory = Factory(worker: false);
        _admin = await AdminAsync(_factory);
        var services = _factory.Services;
        _clock = new SettableTime(DateTimeOffset.UtcNow);
        _outbox = ActivatorUtilities.CreateInstance<WebhookOutbox>(services, _clock);
        var sender = new WebhookSender(policy ?? new OutboundPolicy(() => Receiver), Quick, _clock);
        _dispatcher = ActivatorUtilities.CreateInstance<WebhookDispatcher>(services, sender, _outbox, Quick, _clock);
    }

    [TestMethod]
    public async Task AFailedMessageIsTriedAgainAfterEachWaitThenGivenUp()
    {
        await StartAsync();
        var hook = (await CreateAsync(_admin)).Webhook;
        Receiver.Answer(HttpStatusCode.ServiceUnavailable, HttpStatusCode.InternalServerError, (HttpStatusCode)429);
        await _outbox.QueueTestAsync(TenantOf(hook), hook.Id, Token);

        var first = await _dispatcher.SendDueAsync(Token);
        _clock.Advance(TimeSpan.FromMilliseconds(90));
        var early = await _dispatcher.SendDueAsync(Token);
        _clock.Advance(TimeSpan.FromMilliseconds(10));
        var second = await _dispatcher.SendDueAsync(Token);
        _clock.Advance(TimeSpan.FromMilliseconds(150));
        var early2 = await _dispatcher.SendDueAsync(Token);
        _clock.Advance(TimeSpan.FromMilliseconds(50));
        var third = await _dispatcher.SendDueAsync(Token);
        _clock.Advance(TimeSpan.FromHours(1));
        var after = await _dispatcher.SendDueAsync(Token);

        Assert.AreEqual((1, 0, 1, 0, 1, 0), (first, early, second, early2, third, after));
        var delivery = (await DeliveriesAsync(_admin, hook.Id)).Single();
        Assert.AreEqual((WebhookDeliveryState.Failed, 3, 429), (delivery.State, delivery.Attempts, delivery.Status));
        Assert.AreEqual(3, Receiver.Requests.Count);
        Assert.AreEqual(1, Receiver.Requests.Select(r => r.Headers["webhook-id"]).Distinct().Count(), "Same id");
    }

    [TestMethod]
    public async Task AWebhookFailingTooOftenInARowIsTurnedOff()
    {
        await StartAsync();
        var hook = (await CreateAsync(_admin)).Webhook;
        Receiver.Answer(Enumerable.Repeat(HttpStatusCode.BadGateway, 10).ToArray());
        await QueueFilesAsync(hook, 3);

        for (var round = 0; round < 5; round++)
        {
            await _dispatcher.SendDueAsync(Token);
            _clock.Advance(TimeSpan.FromSeconds(1));
        }

        var row = await RowAsync(hook.Id);
        var deliveries = await DeliveriesAsync(_admin, hook.Id);
        Assert.IsFalse(row.Enabled);
        Assert.IsNotNull(row.TurnedOffByFailures);
        Assert.AreEqual(Quick.TurnOffAfter, row.FailuresInARow);
        Assert.AreEqual(Quick.TurnOffAfter, Receiver.Requests.Count, "Nothing sent once turned off");
        Assert.IsTrue(deliveries.All(d => d.State == WebhookDeliveryState.Failed));
    }

    [TestMethod]
    public async Task TurnedOnAgainItsFailuresAreForgotten()
    {
        await StartAsync();
        var hook = (await CreateAsync(_admin)).Webhook;
        Receiver.Answer(HttpStatusCode.Gone);
        await _outbox.QueueTestAsync(TenantOf(hook), hook.Id, Token);
        await _dispatcher.SendDueAsync(Token);
        var gone = await RowAsync(hook.Id);

        var input = new WebhookInput(hook.Name, hook.Url, hook.Events, true);
        using var put = await _admin.PutAsJsonAsync($"{Hooks}/{hook.Id}", input, TokenClients.Json, Token);
        var again = await RowAsync(hook.Id);

        Assert.IsFalse(gone.Enabled, "A 410 turns it off at once");
        Assert.IsNotNull(gone.TurnedOffByFailures);
        Assert.IsTrue(again.Enabled);
        Assert.AreEqual((0, (DateTime?)null), (again.FailuresInARow, again.TurnedOffByFailures));
    }

    [TestMethod]
    [DataRow(HttpStatusCode.Found, "redirect")]
    [DataRow(HttpStatusCode.PermanentRedirect, "redirect")]
    [DataRow(HttpStatusCode.BadRequest, "refused the message")]
    [DataRow(HttpStatusCode.Unauthorized, "refused the message")]
    public async Task RedirectsAndRefusalsAreNotTriedAgain(HttpStatusCode status, string reason)
    {
        await StartAsync();
        var hook = (await CreateAsync(_admin)).Webhook;
        Receiver.Answer(status);
        await _outbox.QueueTestAsync(TenantOf(hook), hook.Id, Token);

        await _dispatcher.SendDueAsync(Token);
        _clock.Advance(TimeSpan.FromHours(1));
        await _dispatcher.SendDueAsync(Token);

        var delivery = (await DeliveriesAsync(_admin, hook.Id)).Single();
        Assert.AreEqual((WebhookDeliveryState.Failed, 1), (delivery.State, delivery.Attempts));
        Assert.Contains(reason, delivery.Error!);
        Assert.AreEqual(1, Receiver.Requests.Count, "The redirect's address is never called");
    }

    [TestMethod]
    [DataRow("https://localhost:9/sfe")]
    public async Task ANameLeadingToTheServersOwnComputerIsRefusedWhenConnecting(string url)
    {
        await StartAsync(new OutboundPolicy());
        var hook = (await CreateAsync(_admin, url)).Webhook;
        await _outbox.QueueTestAsync(TenantOf(hook), hook.Id, Token);

        await _dispatcher.SendDueAsync(Token);

        var delivery = (await DeliveriesAsync(_admin, hook.Id)).Single();
        Assert.AreEqual(WebhookDeliveryState.Failed, delivery.State, delivery.Error);
        Assert.Contains("own computer", delivery.Error!);
    }

    [TestMethod]
    public async Task ATurnedOffWebhookGetsNoEventsButItsTest()
    {
        await StartAsync();
        var hook = (await CreateAsync(_admin)).Webhook;
        var input = new WebhookInput(hook.Name, hook.Url, hook.Events, false);
        using (await _admin.PutAsJsonAsync($"{Hooks}/{hook.Id}", input, TokenClients.Json, Token)) { }

        await QueueFilesAsync(hook, 1);
        await _outbox.QueueTestAsync(TenantOf(hook), hook.Id, Token);
        await _dispatcher.SendDueAsync(Token);

        var delivery = (await DeliveriesAsync(_admin, hook.Id)).Single();
        Assert.AreEqual((WebhookEvents.Test, WebhookDeliveryState.Delivered), (delivery.Event, delivery.State));
    }

    [TestMethod]
    public async Task OnlyTheLastMessagesAreKept()
    {
        await StartAsync();
        var hook = (await CreateAsync(_admin)).Webhook;
        for (var i = 0; i < WebhookStore.KeptDeliveries + 5; i++)
            await _outbox.QueueTestAsync(TenantOf(hook), hook.Id, Token);

        while (await _dispatcher.SendDueAsync(Token) > 0) { }

        await using var db = Library.AccessContext();
        Assert.AreEqual(WebhookStore.KeptDeliveries, await db.WebhookDeliveries.CountAsync(Token));
        Assert.AreEqual(WebhookStore.KeptDeliveries + 5, Receiver.Requests.Count);
    }

    private async Task QueueFilesAsync(WebhookInfo hook, int times)
    {
        for (var i = 0; i < times; i++)
        {
            var news = WebhookPayloads.FilesAdded(TenantOf(hook), 2, [new WebhookPath("Media/a.jpg")]);
            await _outbox.QueueAsync(news, Token);
        }
    }

    private int TenantOf(WebhookInfo hook)
    {
        using var db = Library.AccessContext();
        return db.Webhooks.Single(w => w.Id == hook.Id).TenantId;
    }

    private async Task<Webhook> RowAsync(int id)
    {
        await using var db = Library.AccessContext();
        return await db.Webhooks.AsNoTracking().SingleAsync(w => w.Id == id, Token);
    }
}
