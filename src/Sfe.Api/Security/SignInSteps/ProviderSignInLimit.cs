using System.Collections.Concurrent;
using Otools.Net.Sfe.Api.Security.SessionCookies;

namespace Otools.Net.Sfe.Api.Security.SignInSteps;

/// <summary>
/// Failed sign-ins to providers, per account and hour (audit B8, plan 6.1): an account allowed to make connections
/// could otherwise try passwords against any WebDAV, SFTP or FTP server through SFE as fast as it answers. After
/// <see cref="MaxFailures"/> refusals (400, 409) of the sign-in routes within <see cref="Window"/>, they answer 429
/// until the hour has passed. Memory only: one small entry per account that failed lately.
/// </summary>
public sealed class ProviderSignInLimit(TimeProvider clock) : IEndpointFilter
{
    /// <summary>Failed sign-ins of an account in <see cref="Window"/> before it is refused.</summary>
    public const int MaxFailures = 10;

    /// <summary>The time failures are counted over.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromHours(1);

    private readonly ConcurrentDictionary<int, Queue<DateTimeOffset>> _failures = new();

    /// <summary>The filter of the sign-in routes: the server's one instance, which keeps the counts.</summary>
    public static ValueTask<object?> FilterAsync(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next
    ) => context.HttpContext.RequestServices.GetRequiredService<ProviderSignInLimit>().InvokeAsync(context, next);

    /// <inheritdoc/>
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        if (context.HttpContext.User.UserId() is not { } userId)
            return await next(context);
        var now = clock.GetUtcNow();
        if (Count(userId, now) >= MaxFailures)
        {
            return TypedResults.Problem(
                $"Too many failed sign-ins to storage providers: try again within the hour.",
                statusCode: StatusCodes.Status429TooManyRequests
            );
        }

        var result = await next(context);
        // A handler's Results<…> wraps the answer it chose.
        var answer = result is INestedHttpResult nested ? nested.Result : result;
        if (
            answer is IStatusCodeHttpResult
            {
                StatusCode: StatusCodes.Status400BadRequest or StatusCodes.Status409Conflict
            }
        )
        {
            var failures = _failures.GetOrAdd(userId, _ => new Queue<DateTimeOffset>());
            lock (failures)
                failures.Enqueue(now);
        }
        return result;
    }

    private int Count(int userId, DateTimeOffset now)
    {
        if (!_failures.TryGetValue(userId, out var failures))
            return 0;
        lock (failures)
        {
            while (failures.TryPeek(out var first) && now - first >= Window)
                failures.Dequeue();
            if (failures.Count == 0)
                _failures.TryRemove(userId, out _);
            return failures.Count;
        }
    }
}
