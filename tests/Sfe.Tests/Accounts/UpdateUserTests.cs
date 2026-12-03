using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Accounts;

/// <summary>
/// <see cref="AccessService.UpdateUserAsync"/>: each check in its order (the first failing field answers), the last
/// administrator kept, and what a change writes (name, status, password, unlock, the security stamp).
/// </summary>
[TestClass]
public sealed class UpdateUserTests
{
    private TestLibrary _library = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private AccessService _accounts = null!;
    private int _admin;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        _library = new TestLibrary();
        _factory = ApiClients.CreateFactory(_library);
        (await ApiClients.SetUpAsync(_factory, Token)).Dispose();
        _accounts = _factory.Services.GetRequiredService<AccessService>();
        _admin = (await _accounts.GetUsersAsync(null, Token)).Single(u => u.UserName == ApiClients.AdminName).Id;
    }

    [TestCleanup]
    public void Cleanup()
    {
        _factory.Dispose();
        _library.Dispose();
    }

    [TestMethod]
    public async Task EachWrongValueIsRefusedByItsField()
    {
        var bob = await CreateAsync("bob");
        await CreateAsync("carol");
        var tooLong = new string('x', AccessService.MaxNameLength + 1);

        Assert.AreEqual(AccessStatus.NotFound, (await UpdateAsync(99_999, new UserInput("x"))).Status);
        AssertRefused("userName", await UpdateAsync(bob, new UserInput("")));
        AssertRefused("userName", await UpdateAsync(bob, new UserInput("carol")), "There is already an account named");
        AssertRefused("password", await UpdateAsync(bob, new UserInput("bob", Password: "short")));
        AssertRefused(
            "kind",
            await UpdateAsync(bob, new UserInput("bob", Kind: UserKind.Guest, IsServerAdmin: true)),
            "A guest account cannot be a server administrator."
        );
        AssertRefused("displayName", await UpdateAsync(bob, new UserInput("bob", tooLong)));
        AssertRefused("email", await UpdateAsync(bob, new UserInput("bob", Email: "not an address")));
        AssertRefused("groupIds", await UpdateAsync(bob, new UserInput("bob", GroupIds: [99_999])));
        // Several wrong values: the first in that order answers.
        AssertRefused("userName", await UpdateAsync(bob, new UserInput("carol", tooLong, Email: "no")));
        AssertRefused(
            "kind",
            await UpdateAsync(bob, new UserInput("bob", tooLong, Kind: UserKind.Guest, IsServerAdmin: true))
        );
    }

    [TestMethod]
    public async Task AnAccountOfAnotherDirectoryKeepsItsNameAndPassword()
    {
        var bob = await CreateAsync("bob");
        await ChangeAsync(bob, user => user.Source = "ldap");

        AssertRefused(
            "password",
            await UpdateAsync(bob, new UserInput("bob", Password: "a-good-long-password-1")),
            "Its sign-in directory keeps this account's password."
        );
        var renamed = await UpdateAsync(bob, new UserInput("robert", "Bob B"));

        Assert.AreEqual(AccessStatus.Ok, renamed.Status);
        Assert.AreEqual(("bob", "Bob B"), (renamed.Value!.UserName, renamed.Value.DisplayName));
    }

    [TestMethod]
    public async Task TheLastServerAdministratorStays()
    {
        var demoted = await UpdateAsync(_admin, new UserInput(ApiClients.AdminName, IsServerAdmin: false));
        var disabled = await UpdateAsync(
            _admin,
            new UserInput(ApiClients.AdminName, IsServerAdmin: true, Disabled: true)
        );
        var scoped = await _accounts.UpdateUserAsync(
            _admin,
            new UserInput(ApiClients.AdminName, "Admin", IsServerAdmin: false),
            tenantScope: (await _accounts.GetTenantsAsync(Token)).Single().Id,
            Token
        );

        Assert.AreEqual(AccessStatus.Conflict, demoted.Status);
        Assert.AreEqual("This is the last server administrator: make another one first.", demoted.Problem);
        Assert.AreEqual(AccessStatus.Conflict, disabled.Status);
        Assert.AreEqual(AccessStatus.Ok, scoped.Status, "a space's administrator leaves the status as it is");
        Assert.IsTrue(scoped.Value!.IsServerAdmin);
    }

    [TestMethod]
    public async Task AChangeOfStatusOrPasswordRenewsTheStampAndUnlockClearsTheFailures()
    {
        var bob = await CreateAsync("bob");
        await ChangeAsync(bob, user =>
        {
            user.FailedSignIns = 3;
            user.LockedUntil = DateTime.UtcNow.AddHours(1);
        });
        var stamp = await StampAsync(bob);

        var named = await UpdateAsync(bob, new UserInput(" robert ", "  Bob B  ", Email: "bob@example.com"));
        var afterName = await StampAsync(bob);
        await UpdateAsync(bob, new UserInput("robert", Password: "a-good-long-password-1", AskPasswordChange: true));
        var afterPassword = await StampAsync(bob);
        await UpdateAsync(bob, new UserInput("robert", Unlock: true));
        var unlocked = await ReadAsync(bob);

        Assert.AreEqual(
            ("robert", "Bob B", "bob@example.com"),
            (named.Value!.UserName, named.Value.DisplayName, named.Value.Email)
        );
        Assert.AreEqual(stamp, afterName, "a name is no access");
        Assert.AreNotEqual(afterName, afterPassword);
        Assert.AreEqual(afterPassword, unlocked.SecurityStamp, "unlocking changes no access");
        Assert.AreEqual((0, (DateTime?)null), (unlocked.FailedSignIns, unlocked.LockedUntil));
    }

    private async Task<int> CreateAsync(string name) =>
        (await _accounts.CreateUserAsync(new UserInput(name, Password: $"{name}-password-1"), null, Token)).Value!.Id;

    private Task<AccessResult<UserInfo>> UpdateAsync(int id, UserInput input) =>
        _accounts.UpdateUserAsync(id, input, null, Token);

    private static void AssertRefused(string field, AccessResult<UserInfo> result, string? message = null)
    {
        Assert.AreEqual(AccessStatus.Invalid, result.Status);
        Assert.AreEqual(field, result.Errors!.Keys.Single());
        if (message is not null)
            StringAssert.StartsWith(result.Errors[field].Single(), message);
    }

    private async Task ChangeAsync(int id, Action<UserAccount> change)
    {
        var factory = _factory.Services.GetRequiredService<IDbContextFactory<AccessDbContext>>();
        await using var db = await factory.CreateDbContextAsync(Token);
        change(await db.Users.SingleAsync(u => u.Id == id, Token));
        await db.SaveChangesAsync(Token);
    }

    private async Task<UserAccount> ReadAsync(int id)
    {
        var factory = _factory.Services.GetRequiredService<IDbContextFactory<AccessDbContext>>();
        await using var db = await factory.CreateDbContextAsync(Token);
        return await db.Users.AsNoTracking().SingleAsync(u => u.Id == id, Token);
    }

    private async Task<string?> StampAsync(int id) => (await ReadAsync(id)).SecurityStamp;
}
