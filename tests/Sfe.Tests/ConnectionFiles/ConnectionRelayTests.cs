using System.Net;
using System.Net.Http.Json;
using Otools.Net.Sfe.Api.Security.SignInSteps;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.ConnectionFiles;

/// <summary>
/// The server as a relay (audit B8, plan 6.1): typed addresses only to the hosts <c>Sfe:Connections:AllowedHosts</c>
/// names, and failed sign-ins to providers limited per account and hour (<see cref="ProviderSignInLimit"/>).
/// </summary>
[TestClass]
public sealed class ConnectionRelayTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow("dav.example.com", true)]
    [DataRow("DAV.example.com.", true)]
    [DataRow("files.home.example", true)]
    [DataRow("home.example", false)]
    [DataRow("evil.example", false)]
    [DataRow("dav.example.com.evil.example", false)]
    public void ATypedHostMustBeNamed(string host, bool allowed)
    {
        string[] names = ["dav.example.com", "*.home.example"];
        var rule = new OutboundRule([], TypedHosts: names);

        Assert.AreEqual(allowed, OutboundRule.AllowsTyped(names, host), host);
        Assert.AreEqual(allowed, rule.Allows(new Uri($"https://{host.TrimEnd('.')}/remote.php")), host);
    }

    [TestMethod]
    public void NoListMeansAnyHostAndAFileServerIsRefusedBeforeAnyConnection()
    {
        Assert.IsTrue(OutboundRule.AllowsTyped([], "anything.example"));
        Assert.IsTrue(new OutboundRule([]).Allows(new Uri("https://anything.example/")));

        var options = new ConnectionOptions { AllowedHosts = ["sftp.example.com"] };
        var refused = Assert.ThrowsExactly<RemoteStorageException>(() =>
            OutboundPolicy.CheckTypedHost("10.0.0.5", options)
        );
        Assert.AreEqual(RemoteErrorKind.Refused, refused.Kind);
        StringAssert.Contains(refused.Message, "10.0.0.5");
    }

    [TestMethod]
    public async Task FailedSignInsToProvidersWaitAfterTenAnHour()
    {
        using var library = new TestLibrary();
        await using var factory = ApiClients.CreateFactory(library);
        using var admin = await ApiClients.SetUpAsync(factory, TestContext.CancellationToken);

        var answers = new List<HttpStatusCode>();
        for (var i = 0; i <= ProviderSignInLimit.MaxFailures; i++)
        {
            using var answer = await admin.PostAsJsonAsync(
                $"{V1}/connections/authorize",
                new
                {
                    kind = "webdav",
                    name = "Guess",
                    level = "account",
                    method = "password",
                    fields = new Dictionary<string, string> { ["address"] = "not an address" },
                },
                TestContext.CancellationToken
            );
            answers.Add(answer.StatusCode);
        }

        Assert.IsTrue(
            answers
                .Take(ProviderSignInLimit.MaxFailures)
                .All(status => status is HttpStatusCode.BadRequest or HttpStatusCode.Conflict),
            string.Join(", ", answers)
        );
        Assert.AreEqual(HttpStatusCode.TooManyRequests, answers[^1]);
    }
}
