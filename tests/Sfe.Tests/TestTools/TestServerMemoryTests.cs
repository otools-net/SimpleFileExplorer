using System.Runtime.CompilerServices;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.TestTools;

/// <summary>
/// A test server is gone from memory once disposed: the full suite starts thousands, and kept ones took its test host
/// past 10 GB (plan 8.0, 2026-11-30).
/// </summary>
[TestClass]
public sealed class TestServerMemoryTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task ATestServerIsCollectedOnceDisposed()
    {
        using var library = new TestLibrary();
        var services = await StartAndDisposeAsync(library, TestContext.CancellationToken);

        // Work the disposal started (workers stopping) may hold it a moment longer.
        for (var i = 0; i < 50 && services.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            if (services.IsAlive)
                await Task.Delay(100, TestContext.CancellationToken);
        }

        if (services.IsAlive)
            MemoryProbe.DumpIfAsked();
        Assert.IsFalse(services.IsAlive, "the server's services are still referenced after its disposal");
    }

    /// <summary>Not inlined: nothing of the server stays on this method's frame.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task<WeakReference> StartAndDisposeAsync(TestLibrary library, CancellationToken token)
    {
        await using var factory = ApiClients.CreateFactory(library);
        using var admin = await ApiClients.SetUpAsync(factory, token);
        return new WeakReference(factory.Services);
    }
}
