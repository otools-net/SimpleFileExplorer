using System.Reflection;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Otools.Net.Sfe.Tests.TestTools;

namespace Otools.Net.Sfe.Tests.Infrastructure;

/// <summary>
/// Disposes the limiters of ASP.NET's rate-limiting middleware when a test server stops. The middleware never disposes
/// them, and their timer runs for good: through the middleware (its logger, the rest of the pipeline) it kept every
/// test server of the suite in memory (its test host past 10 GB, plan 8.0). A real server has one app per process, so
/// the app keeps ASP.NET's middleware; tests reach its private fields (owner's choice, 2026-11-30):
/// <see cref="TestServerMemoryTests"/> fails if ASP.NET changes them.
/// </summary>
public sealed class RateLimiterDisposal : IStartupFilter
{
    private const string MiddlewareType = "Microsoft.AspNetCore.RateLimiting.RateLimitingMiddleware";

    /// <summary>Objects walked at most from the pipeline's start: middleware and the closures between them.</summary>
    private const int MostWalked = 10_000;

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) =>
        app =>
        {
            var lifetime = app.ApplicationServices.GetRequiredService<IHostApplicationLifetime>();
            // First in the pipeline: what it is given is everything after it, once built.
            app.Use(pipeline =>
            {
                lifetime.ApplicationStopped.Register(() => DisposeLimiters(pipeline));
                return pipeline;
            });
            next(app);
        };

    /// <summary>The limiters of every rate-limiting middleware reached from <paramref name="pipeline"/>.</summary>
    internal static int DisposeLimiters(RequestDelegate pipeline)
    {
        var disposed = 0;
        foreach (var middleware in Walk(pipeline).Where(o => o.GetType().FullName == MiddlewareType))
        {
            foreach (var field in FieldsOf(middleware.GetType()))
            {
                if (field.GetValue(middleware) is PartitionedRateLimiter<HttpContext> limiter)
                {
                    limiter.Dispose();
                    disposed++;
                }
            }
        }
        return disposed;
    }

    /// <summary>
    /// The delegates' targets from <paramref name="start"/> on, through the fields holding a delegate or an object
    /// that does (middleware, closures): never the services behind them.
    /// </summary>
    private static IEnumerable<object> Walk(Delegate start)
    {
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var queue = new Queue<object>([start]);
        while (queue.Count > 0 && seen.Count < MostWalked)
        {
            var current = queue.Dequeue();
            if (!seen.Add(current))
                continue;
            if (current is Delegate step)
            {
                if (step.Target is { } target)
                    queue.Enqueue(target);
                continue;
            }
            yield return current;
            foreach (var field in FieldsOf(current.GetType()))
            {
                if (field.GetValue(current) is { } value && (value is Delegate || HoldsDelegates(value.GetType())))
                    queue.Enqueue(value);
            }
        }
    }

    private static bool HoldsDelegates(Type type) =>
        !type.IsValueType
        && type != typeof(string)
        && FieldsOf(type).Any(f => typeof(Delegate).IsAssignableFrom(f.FieldType));

    private static IEnumerable<FieldInfo> FieldsOf(Type type)
    {
        for (var current = type; current is not null && current != typeof(object); current = current.BaseType)
        {
            foreach (
                var field in current.GetFields(
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly
                )
            )
            {
                yield return field;
            }
        }
    }
}
