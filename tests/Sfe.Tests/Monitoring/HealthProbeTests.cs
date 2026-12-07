using Otools.Net.Sfe.Api.Monitoring;

namespace Otools.Net.Sfe.Tests.Monitoring;

/// <summary>
/// Where <c>--health</c> asks (<see cref="HealthProbe"/>): the first http address SFE listens on, a wildcard host
/// asked as <c>localhost</c>, under the base address given.
/// </summary>
[TestClass]
public sealed class HealthProbeTests
{
    [TestMethod]
    [DataRow("http://+:8080", "http://localhost:8080/health/ready")]
    [DataRow("http://*:5080", "http://localhost:5080/health/ready")]
    [DataRow("https://*:8443;http://0.0.0.0:8080", "http://localhost:8080/health/ready")]
    [DataRow("http://[::]:80", "http://localhost/health/ready")]
    [DataRow("HTTP://+:8080", "http://localhost:8080/health/ready")]
    [DataRow("https://localhost:8443", "https://localhost:8443/health/ready")]
    [DataRow("http://localhost:8080/sfe/", "http://localhost:8080/sfe/health/ready")]
    [DataRow("http://plus.example:8080", "http://plus.example:8080/health/ready")]
    public void TheReadinessRouteOfTheListeningAddressIsAsked(string listening, string asked) =>
        Assert.AreEqual(asked, HealthProbe.ProbeAddress(listening)?.ToString());

    [TestMethod]
    [DataRow("")]
    [DataRow(";")]
    [DataRow("ftp://localhost")]
    [DataRow("localhost:8080")]
    public void SomethingElseThanAnHttpAddressIsRefused(string listening) =>
        Assert.IsNull(HealthProbe.ProbeAddress(listening));

    [TestMethod]
    public void WithoutTheSwitchNothingIsAsked() => Assert.IsNull(HealthProbe.TryRun(["--urls", "http://+:1"]));

    [TestMethod]
    public void AWrongAddressStopsAtOnce() => Assert.AreEqual(2, HealthProbe.TryRun(["--health", "ftp://x"]));
}
