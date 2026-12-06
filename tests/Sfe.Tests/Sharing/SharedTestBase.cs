using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.Sharing;
using Otools.Net.Sfe.Core.Access.Sharing;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Logs;
using Otools.Net.Sfe.Tests.Infrastructure;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.Sharing;

/// <summary>
/// What the tests of the guests' routes of public shares share: a server with shares on, its administrator making
/// shares, guests opening them from an address of their own, and a look at the database and the log.
/// </summary>
public abstract class SharedTestBase
{
    protected const string Shared = $"{V1}/shared";

    private readonly List<IDisposable> _disposables = [];

    protected TestLibrary Library { get; private set; } = null!;

    public TestContext TestContext { get; set; } = null!;

    protected CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public void InitializeLibrary() => Library = new TestLibrary();

    [TestCleanup]
    public void CleanupLibrary()
    {
        foreach (var disposable in Enumerable.Reverse(_disposables))
            disposable.Dispose();
        Library.Dispose();
    }

    /// <summary>A server with the space's shares on, and more settings.</summary>
    protected WebApplicationFactory<Program> Factory(Action<IDictionary<string, string?>>? configure = null)
    {
        var factory = ApiClients.CreateFactory(Library, settings =>
        {
            settings["Sfe:Shares:Enabled"] = "true";
            configure?.Invoke(settings);
        });
        _disposables.Add(factory);
        return factory;
    }

    /// <summary>The server administrator's client and its share routes.</summary>
    protected async Task<(HttpClient Admin, ShareClient Shares)> AdminAsync(WebApplicationFactory<Program> factory)
    {
        var admin = Keep(await ApiClients.SetUpAsync(factory, Token));
        return (admin, new ShareClient(admin, Token));
    }

    /// <summary>A visitor without an account, from <paramref name="address"/>.</summary>
    protected GuestClient Guest(WebApplicationFactory<Program> factory, string address = "192.0.2.10") =>
        new(Keep(ApiClients.CreateFrom(factory, address)), Token);

    /// <summary>The token of a share's link.</summary>
    protected static string TokenOf(PublicShareInfo share) => share.Link![PublicShareViews.LinkStart.Length..];

    /// <summary>A share made by the administrator, and a guest that opened it.</summary>
    protected async Task<(PublicShareInfo Share, GuestClient Guest)> OpenedAsync(
        WebApplicationFactory<Program> factory,
        ShareClient shares,
        PublicShareInput input,
        string address = "192.0.2.10"
    )
    {
        var share = await shares.CreateAsync(input);
        var guest = Guest(factory, address);
        await guest.OpenOkAsync(TokenOf(share), input.Password);
        return (share, guest);
    }

    /// <summary>The share's row as the database holds it.</summary>
    protected async Task<PublicShare> RowAsync(WebApplicationFactory<Program> factory, long id)
    {
        await using var db = await AccessDbAsync(factory);
        return await db.PublicShares.AsNoTracking().SingleAsync(s => s.Id == id, Token);
    }

    /// <summary>Changes the share's row in the database, and tells the caches.</summary>
    protected async Task UpdateRowAsync(WebApplicationFactory<Program> factory, long id, Action<PublicShare> change)
    {
        await using (var db = await AccessDbAsync(factory))
        {
            var row = await db.PublicShares.SingleAsync(s => s.Id == id, Token);
            change(row);
            await db.SaveChangesAsync(Token);
        }
        factory.Services.GetRequiredService<Core.Access.AccessChanges>().Changed();
    }

    /// <summary>Every message of the server's log so far.</summary>
    protected async Task<string> LogTextAsync(WebApplicationFactory<Program> factory)
    {
        await factory.Services.GetRequiredService<AuditLogService>().FlushAsync(cancellationToken: Token);
        await using var db = await AccessDbAsync(factory);
        var entries = await db.LogEntries.Select(e => e.Message + " " + e.Exception).ToListAsync(Token);
        return string.Join("\n", entries);
    }

    /// <summary>Turns the space's shares on or off, as its administrator does.</summary>
    protected async Task SetSharesAsync(HttpClient admin, bool enabled)
    {
        var values = new Dictionary<string, System.Text.Json.Nodes.JsonNode?> { ["shares.enabled"] = enabled };
        using var response = await admin.PatchAsJsonAsync(
            $"{V1}/settings?level=tenant",
            new Core.Settings.Levels.SettingChanges(values),
            Json,
            Token
        );
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
    }

    protected HttpClient Keep(HttpClient client)
    {
        _disposables.Add(client);
        return client;
    }

    private Task<AccessDbContext> AccessDbAsync(WebApplicationFactory<Program> factory) =>
        factory.Services.GetRequiredService<IDbContextFactory<AccessDbContext>>().CreateDbContextAsync(Token);
}
