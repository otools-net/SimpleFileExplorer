using Microsoft.Extensions.Logging.Abstractions;
using Otools.Net.Sfe.Api.Endpoints.ChangeFeed;

namespace Otools.Net.Sfe.Tests.Browsing;

/// <summary>
/// The change feeds per caller: only the end-to-end tests' server, in Development, raises them; nothing lowers the
/// protection of a production server.
/// </summary>
[TestClass]
public sealed class ChangeFeedLimitTests
{
    [TestMethod]
    public void TheTestVariableRaisesTheLimitInDevelopment()
    {
        var limit = new ChangeFeedLimit(development: true, "64", NullLogger.Instance);

        Assert.AreEqual(64, limit.PerCaller);
    }

    [TestMethod]
    [DataRow(false, "64", DisplayName = "outside Development")]
    [DataRow(true, null, DisplayName = "unset")]
    [DataRow(true, "2", DisplayName = "lower")]
    [DataRow(true, "-1", DisplayName = "negative")]
    [DataRow(true, "many", DisplayName = "not a number")]
    public void OtherwiseTheLimitStays(bool development, string? raise)
    {
        var limit = new ChangeFeedLimit(development, raise, NullLogger.Instance);

        Assert.AreEqual(ChangeEndpoints.MaxStreamsPerCaller, limit.PerCaller);
    }
}
