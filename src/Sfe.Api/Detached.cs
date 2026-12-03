namespace Otools.Net.Sfe.Api;

/// <summary>
/// Startup work run without the caller's <c>AsyncLocal</c> values. Under <c>WebApplicationFactory</c> (the tests),
/// <c>Main</c> runs with one of the test host's own set (<c>HostFactoryResolver</c>), and every timer started from
/// there captured it: SQLite's connection pools (process-wide) and the rate limiter kept each disposed test server,
/// its clients and its services in memory (the suite's test host past 10 GB). A server started as an app has no such
/// value: nothing changes there.
/// </summary>
internal static class Detached
{
    // Named as Task.Run, which they stand for (`Detached.Run` where `Task.Run` would be): no Async suffix.
    public static Task Run(Func<Task> work)
    {
        using (ExecutionContext.SuppressFlow())
            return Task.Run(work);
    }

    public static Task<T> Run<T>(Func<Task<T>> work)
    {
        using (ExecutionContext.SuppressFlow())
            return Task.Run(work);
    }
}
