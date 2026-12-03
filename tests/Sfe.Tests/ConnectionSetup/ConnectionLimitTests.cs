using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.ConnectionSetup;

/// <summary>
/// The per-caller limit of a connection's files (<see cref="RequestLimits.Connections"/>): one caller holds at most
/// <see cref="RequestLimits.ConnectionConcurrency"/> provider answers at once and queues a bounded number more, so a
/// flood of listings or reads from one account can't hold every provider call of the server.
/// </summary>
[TestClass]
public sealed class ConnectionLimitTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task OneCallerHoldsAFewAtOnceQueuesABoundedNumberAndIsRefusedBeyond()
    {
        var partition = RequestLimits.ConnectionsPartition("user:1");
        using var limiter = partition.Factory(partition.PartitionKey);

        var held = Enumerable
            .Range(0, RequestLimits.ConnectionConcurrency)
            .Select(_ => limiter.AttemptAcquire())
            .ToList();
        var overHeld = limiter.AttemptAcquire();
        var queued = Enumerable
            .Range(0, RequestLimits.ConnectionQueue)
            .Select(_ => limiter.AcquireAsync(cancellationToken: TestContext.CancellationToken))
            .ToList();
        using var refused = await limiter.AcquireAsync(cancellationToken: TestContext.CancellationToken);
        held[0].Dispose();
        using var firstQueued = await queued[0];

        Assert.IsTrue(held.All(lease => lease.IsAcquired));
        Assert.IsFalse(overHeld.IsAcquired, "No more at once");
        Assert.IsTrue(queued.Skip(1).All(lease => !lease.IsCompleted), "The next ones wait their turn");
        Assert.IsFalse(refused.IsAcquired, "Beyond the queue: refused at once");
        Assert.IsTrue(firstQueued.IsAcquired, "The oldest waiting goes first when one ends");
        foreach (var lease in held.Skip(1))
            lease.Dispose();
    }

    [TestMethod]
    [DataRow("/api/v1/connections/{id:int}/browse")]
    [DataRow("/api/v1/connections/{id:int}/files/raw/{**path}")]
    [DataRow("/api/v1/connections/{id:int}/files/text")]
    [DataRow("/api/v1/connections/{id:int}/archive/")]
    public async Task AConnectionsFilesGoThroughTheLimit(string pattern)
    {
        using var library = new TestLibrary();
        await using var factory = ApiClients.CreateFactory(library);
        (await ApiClients.SetUpAsync(factory, TestContext.CancellationToken)).Dispose();

        var routes = factory
            .Services.GetRequiredService<EndpointDataSource>()
            .Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText == pattern)
            .ToList();

        Assert.IsNotEmpty(routes, pattern);
        foreach (var route in routes)
        {
            Assert.AreEqual(
                RequestLimits.Connections,
                route.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName
            );
        }
    }
}
