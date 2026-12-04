using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.Administration;
using Otools.Net.Sfe.Api.Maintenance;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Administration;

/// <summary><c>api/system/addresses</c>: the addresses a phone may open SFE at (QR code of the overview).</summary>
[TestClass]
public sealed class NetworkAddressTests
{
    private static readonly IPAddress[] Lan = [IPAddress.Parse("192.168.1.20"), IPAddress.Parse("10.0.0.5")];

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void EveryAddressGivesTheComputersAddressesOnTheLocalNetwork()
    {
        var (origins, thisComputerOnly) = LocalNetworkAddresses.Describe(
            ["http://[::]:5000", "http://0.0.0.0:5000", "https://*:5001"],
            Lan
        );
        CollectionAssert.AreEqual(
            new[]
            {
                "http://192.168.1.20:5000",
                "http://10.0.0.5:5000",
                "https://192.168.1.20:5001",
                "https://10.0.0.5:5001",
            },
            origins.ToArray()
        );
        Assert.IsFalse(thisComputerOnly);
    }

    [TestMethod]
    public void LoopbackOnlyGivesNoAddressAndSaysSo()
    {
        var (origins, thisComputerOnly) = LocalNetworkAddresses.Describe(
            ["http://localhost:5000", "http://127.0.0.1:5001", "http://[::1]:5002"],
            Lan
        );
        Assert.IsEmpty(origins);
        Assert.IsTrue(thisComputerOnly);
    }

    [TestMethod]
    public void AGivenAddressIsKeptAndLoopbackIsLeftOut()
    {
        var (origins, thisComputerOnly) = LocalNetworkAddresses.Describe(
            ["http://localhost:5000", "http://192.168.1.20:5000", "unix:/tmp/sfe.sock", "not an address"],
            Lan
        );
        CollectionAssert.AreEqual(new[] { "http://192.168.1.20:5000" }, origins.ToArray());
        Assert.IsFalse(thisComputerOnly);
    }

    [TestMethod]
    public void NoAddressKnownIsNotThisComputerOnly()
    {
        var (origins, thisComputerOnly) = LocalNetworkAddresses.Describe([], Lan);
        Assert.IsEmpty(origins);
        Assert.IsFalse(thisComputerOnly);

        // Listening everywhere without a private address (a container, a server on the internet): none either.
        (origins, thisComputerOnly) = LocalNetworkAddresses.Describe(["http://[::]:5000"], []);
        Assert.IsEmpty(origins);
        Assert.IsFalse(thisComputerOnly);
    }

    [TestMethod]
    [DataRow("192.168.0.1", true)]
    [DataRow("10.1.2.3", true)]
    [DataRow("172.16.0.1", true)]
    [DataRow("172.31.255.1", true)]
    [DataRow("172.32.0.1", false)]
    [DataRow("8.8.8.8", false)]
    [DataRow("127.0.0.1", false)]
    [DataRow("169.254.1.1", false)]
    [DataRow("fe80::1", false)]
    public void OnlyPrivateIpv4AddressesAreLocal(string address, bool expected) =>
        Assert.AreEqual(expected, LocalNetworkAddresses.IsPrivate(IPAddress.Parse(address)));

    [TestMethod]
    public async Task OnlyServerAdministratorsGetTheAddresses()
    {
        using var library = new TestLibrary();
        using WebApplicationFactory<Program> factory = ApiClients.CreateFactory(library);
        var token = TestContext.CancellationToken;
        using var admin = await ApiClients.SetUpAsync(factory, token);
        var accounts = factory.Services.GetRequiredService<AccessService>();
        var tenant = (await accounts.GetTenantsAsync(token)).Single(t => t.IsDefault).Id;
        var administrators = (await accounts.GetBuiltInGroupAsync(tenant, BuiltInGroup.Administrators, token))!;
        await accounts.CreateUserAsync(
            new UserInput("ada", Password: "ada-password-1", GroupIds: [administrators.Id]),
            null,
            token
        );
        using var ada = await ApiClients.SignInAsync(factory, "ada", "ada-password-1", token);
        using var visitor = ApiClients.Create(factory);

        var found = await admin.GetFromJsonAsync<NetworkAddresses>($"{V1}/system/addresses", token);
        Assert.IsNotNull(found);
        // The test server listens nowhere: nothing to give, and not "this computer only".
        Assert.IsFalse(found.ThisComputerOnly);
        using (var response = await ada.GetAsync($"{V1}/system/addresses", token))
            Assert.AreEqual(HttpStatusCode.Forbidden, response.StatusCode, "a space administrator");
        using (var response = await visitor.GetAsync($"{V1}/system/addresses", token))
            Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
