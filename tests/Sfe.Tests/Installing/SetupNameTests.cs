using System.Net;
using System.Net.Http.Json;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.ServerSetup;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Installing;

/// <summary>The first space's name given at the setup: checked after the code, before anything is made.</summary>
[TestClass]
public sealed class SetupNameTests
{
    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestMethod]
    public async Task ASpaceNameTooLongIsRefusedAndNothingIsMade()
    {
        using var library = new TestLibrary();
        using var factory = ApiClients.CreateFactory(library);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(RequestGuard.Header, "1");
        var tooLong = new string('x', AccessService.MaxNameLength + 1);

        using var wrongCode = await client.PostAsJsonAsync(
            $"{V1}/setup",
            new SetupInput("not-the-code-at-all", "admin", "admin-password", LibraryName: tooLong),
            Token
        );
        using var refused = await client.PostAsJsonAsync(
            $"{V1}/setup",
            new SetupInput(TestLibrary.SetupCode, "admin", "admin-password", LibraryName: tooLong),
            Token
        );
        using var setup = await client.GetAsync($"{V1}/setup", Token);

        StringAssert.Contains(await wrongCode.Content.ReadAsStringAsync(Token), "\"code\"", "the code comes first");
        Assert.AreEqual(HttpStatusCode.BadRequest, refused.StatusCode);
        StringAssert.Contains(
            await refused.Content.ReadAsStringAsync(Token),
            $"A space's name can have at most {AccessService.MaxNameLength} characters."
        );
        StringAssert.Contains(await setup.Content.ReadAsStringAsync(Token), "\"required\":true");
    }
}
