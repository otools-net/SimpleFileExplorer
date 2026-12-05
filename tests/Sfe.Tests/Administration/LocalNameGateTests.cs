using System.Net;
using Microsoft.Extensions.Configuration;
using Otools.Net.Sfe.Api.LocalName;
using Otools.Net.Sfe.Api.Security.InstallChecks;

namespace Otools.Net.Sfe.Tests.Administration;

/// <summary>
/// When SFE announces its name on the local network (<see cref="LocalNameGate"/>, <see cref="LocalNameSettings"/>):
/// off by default, never in a container, in Local mode or without a private address it listens on.
/// </summary>
[TestClass]
public sealed class LocalNameGateTests
{
    private static readonly MdnsInterface Home = new(
        7,
        IPAddress.Parse("192.168.1.20"),
        IPAddress.Parse("255.255.255.0")
    );
    private static readonly MdnsInterface Virtual = new(
        9,
        IPAddress.Parse("172.20.0.1"),
        IPAddress.Parse("255.255.0.0")
    );
    private static readonly MdnsInterface[] Cards = [Home, Virtual];

    [TestMethod]
    public void ItIsOffByDefault()
    {
        var plan = LocalNameGate.Decide(Settings(enabled: null), ["http://*:5080"], Cards, inContainer: false);

        Assert.AreEqual(LocalNameState.Off, plan.State);
        Assert.IsNull(plan.Host);
        Assert.AreEqual("sfe", LocalNameSettings.Name(Settings(enabled: null)));
    }

    [TestMethod]
    [DataRow("false")]
    [DataRow("yes")]
    [DataRow("")]
    public void AnythingButTrueIsOff(string enabled) =>
        Assert.AreEqual(LocalNameState.Off, Decide(Settings(enabled), ["http://*:5080"]).State);

    [TestMethod]
    public void AWildcardBindingAnnouncesOnEveryPrivateCard()
    {
        var plan = Decide(Settings("True", name: "Photos"), ["http://localhost:5000", "http://*:5080"]);

        Assert.AreEqual(LocalNameState.Starting, plan.State);
        Assert.AreEqual("photos.local", plan.Host!.HostName);
        Assert.AreEqual("http://photos.local:5080", plan.Host.Origin);
        CollectionAssert.AreEqual(Cards, plan.Host.Interfaces.ToArray());
    }

    [TestMethod]
    public void AnAddressBindingAnnouncesOnItsCardOnly()
    {
        var plan = Decide(Settings("true"), ["https://192.168.1.20:5443"]);

        Assert.AreEqual("_https._tcp.local", plan.Host!.ServiceType);
        CollectionAssert.AreEqual(new[] { Home }, plan.Host.Interfaces.ToArray());
    }

    [TestMethod]
    [DataRow("http://localhost:5080", DisplayName = "this computer only")]
    [DataRow("http://127.0.0.1:5080", DisplayName = "loopback address")]
    [DataRow("http://203.0.113.7:80", DisplayName = "a public address")]
    [DataRow("http://files.example.org:80", DisplayName = "a host name")]
    public void WithoutAPrivateAddressNothingIsAnnounced(string bound) =>
        Assert.AreEqual(LocalNameState.NoLocalNetwork, Decide(Settings("true"), [bound]).State);

    [TestMethod]
    public void NoPrivateCardMeansNothingToAnnounceOn() =>
        Assert.AreEqual(
            LocalNameState.NoLocalNetwork,
            LocalNameGate.Decide(Settings("true"), ["http://*:5080"], [], inContainer: false).State
        );

    [TestMethod]
    public void NotInAContainer() =>
        Assert.AreEqual(
            LocalNameState.Container,
            LocalNameGate.Decide(Settings("true"), ["http://*:5080"], Cards, inContainer: true).State
        );

    [TestMethod]
    public void NotOnALocalServer()
    {
        var local = Settings("true", mode: "Local");
        var notChosen = Settings("true", mode: null);

        Assert.AreEqual(LocalNameState.LocalMode, Decide(local, ["http://*:5080"]).State);
        Assert.AreEqual(LocalNameState.LocalMode, Decide(notChosen, ["http://*:5080"]).State, "None set = Local");
    }

    [TestMethod]
    public void AnInvalidNameIsNotAnnounced() =>
        Assert.AreEqual(LocalNameState.InvalidName, Decide(Settings("true", name: "my photos"), ["http://*:80"]).State);

    [TestMethod]
    [DataRow("sfe", true)]
    [DataRow("photos-2", true)]
    [DataRow("A1", true)]
    [DataRow("-sfe", false)]
    [DataRow("sfe-", false)]
    [DataRow("sfe.home", false)]
    [DataRow("my photos", false)]
    [DataRow("été", false)]
    [DataRow("", false)]
    public void ANameIsOneDnsLabel(string name, bool valid) =>
        Assert.AreEqual(valid, LocalNameSettings.IsValidName(name));

    [TestMethod]
    public void ALabelHasAtMost63Characters()
    {
        Assert.IsTrue(LocalNameSettings.IsValidName(new string('a', 63)));
        Assert.IsFalse(LocalNameSettings.IsValidName(new string('a', 64)));
    }

    [TestMethod]
    public void TheCardsNetworkIsWhereItsMaskSays()
    {
        Assert.IsTrue(Home.IsOnSameNetwork(IPAddress.Parse("192.168.1.254")));
        Assert.IsTrue(Home.IsOnSameNetwork(IPAddress.Parse("::ffff:192.168.1.30")));
        Assert.IsFalse(Home.IsOnSameNetwork(IPAddress.Parse("192.168.2.1")));
        Assert.IsFalse(Home.IsOnSameNetwork(IPAddress.Parse("fe80::1")));
    }

    private static LocalNamePlan Decide(IConfiguration settings, string[] bound) =>
        LocalNameGate.Decide(settings, bound, Cards, inContainer: false);

    private static IConfiguration Settings(string? enabled, string? name = null, string? mode = "External") =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    [LocalNameSettings.EnabledKey] = enabled,
                    [LocalNameSettings.NameKey] = name,
                    [ServerModes.Key] = mode,
                }
            )
            .Build();
}
