using System.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Otools.Net.Sfe.Tests.Infrastructure;

/// <summary>
/// What the suite keeps in memory, test after test (plan 8.0: the full run's test host reached 10.8 GB). Off unless
/// <c>SFE_TEST_MEMORY_LOG</c> names a file: after each test, a full collection, then one line: the test, the managed
/// heap and working set (MB), and how many test servers (their root service providers, registered by
/// <see cref="ApiClients.CreateFactory"/>) are still alive although the tests that made them ended. Tests run in
/// parallel: read the numbers as a trend, and a server count that only grows as servers kept by something.
/// <c>agents/tools/tests/memory.mjs</c> sums the log up by test class.
/// </summary>
[TestClass]
public static class MemoryProbe
{
    private static readonly string? Log = Environment.GetEnvironmentVariable("SFE_TEST_MEMORY_LOG");
    private static readonly List<WeakReference<IServiceProvider>> Servers = [];
    private static readonly Lock Gate = new();

    public static bool On => !string.IsNullOrEmpty(Log);

    [GlobalTestCleanup]
    public static void AfterEachTest(TestContext context)
    {
        if (!On)
            return;
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        var heap = GC.GetTotalMemory(false) / (1024 * 1024);
        var workingSet = Process.GetCurrentProcess().WorkingSet64 / (1024 * 1024);
        lock (Gate)
        {
            Servers.RemoveAll(server => !server.TryGetTarget(out _));
            var line =
                $"{DateTime.Now:HH:mm:ss}\t{context.FullyQualifiedTestClassName}.{context.TestName}\t"
                + $"{heap}\t{workingSet}\t{Servers.Count}{Environment.NewLine}";
            File.AppendAllText(Log!, line);
        }
    }

    /// <summary>
    /// With <c>SFE_TEST_DUMP</c> naming a file, writes a full dump of this process there (the runtime's
    /// <c>createdump</c>), for <c>agents/tools/memory-roots/</c> to say what keeps an object alive.
    /// </summary>
    public static void DumpIfAsked()
    {
        var path = Environment.GetEnvironmentVariable("SFE_TEST_DUMP");
        if (string.IsNullOrEmpty(path))
            return;
        var runtime = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        var tool = Path.Combine(runtime, OperatingSystem.IsWindows() ? "createdump.exe" : "createdump");
        using var dump = Process.Start(tool, ["--full", "-f", path]); // .NET 10: it dumps the process starting it
        dump.WaitForExit();
    }

    /// <summary>Registers each test server's root service provider (weakly) when it starts.</summary>
    public sealed class Tracker : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) =>
            app =>
            {
                lock (Gate)
                    Servers.Add(new WeakReference<IServiceProvider>(app.ApplicationServices));
                next(app);
            };
    }
}
