using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.WebSecurity;

/// <summary>
/// The order of <see cref="RequestGuard"/>'s checks before the setup: the header first, then the setup; what stays
/// open (the help, the session, what isn't the API). Each check alone is in its feature's tests (AccessTests,
/// MigrationTests, ServerModeTests, AccessTokenAuthenticationTests).
/// </summary>
[TestClass]
public sealed class RequestGuardTests
{
    private TestLibrary _library = null!;
    private WebApplicationFactory<Program> _factory = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public void Initialize()
    {
        _library = new TestLibrary();
        _factory = ApiClients.CreateFactory(_library);
    }

    [TestCleanup]
    public void Cleanup()
    {
        _factory.Dispose();
        _library.Dispose();
    }

    [TestMethod]
    public async Task AChangeWithoutTheHeaderIsRefusedBeforeTheSetupIsAskedFor()
    {
        using var client = _factory.CreateClient();

        using var response = await client.PostAsync($"{V1}/tags", new StringContent("{}"), Token);

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        StringAssert.Contains(await response.Content.ReadAsStringAsync(Token), RequestGuard.Header);
    }

    [TestMethod]
    public async Task BeforeTheSetupOnlyItsRoutesTheSessionAndTheHelpAnswer()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add(RequestGuard.Header, "1");

        using var config = await client.GetAsync($"{V1}/config", Token);
        using var tags = await client.PostAsync($"{V1}/tags", new StringContent("{}"), Token);
        using var session = await client.GetAsync($"{V1}/session", Token);
        using var help = await client.GetAsync($"{V1}/help", Token);
        using var page = await client.GetAsync("/", Token);

        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, config.StatusCode);
        StringAssert.Contains(await config.Content.ReadAsStringAsync(Token), RequestGuard.SetupRequiredType);
        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, tags.StatusCode, "with the header: the setup comes next");
        Assert.AreEqual(HttpStatusCode.OK, session.StatusCode);
        Assert.AreNotEqual(HttpStatusCode.ServiceUnavailable, help.StatusCode);
        Assert.AreNotEqual(HttpStatusCode.ServiceUnavailable, page.StatusCode, "what isn't the API isn't guarded");
    }
}
