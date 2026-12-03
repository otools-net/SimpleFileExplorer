using Microsoft.AspNetCore.Diagnostics;
using Otools.Net.Sfe.Core.Search;

namespace Otools.Net.Sfe.Api.Endpoints.Scanning;

/// <summary>
/// A search too large to run (<see cref="SearchTooLargeException"/>, from any route that searches: the library, tags,
/// connections) answers 400 with the reason under <c>q</c>, as a validation problem. Not an error of the server:
/// nothing is logged (<see cref="IsQuiet"/>).
/// </summary>
public sealed class SearchProblems(IProblemDetailsService problems) : IExceptionHandler
{
    /// <summary>Exceptions this handler answers, which the exception handler's own error line leaves out.</summary>
    public static bool IsQuiet(Exception exception) => exception is SearchTooLargeException;

    /// <inheritdoc/>
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken
    )
    {
        if (exception is not SearchTooLargeException tooLarge)
            return false;
        httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
        var details = new HttpValidationProblemDetails(new Dictionary<string, string[]> { ["q"] = [tooLarge.Message] })
        {
            Status = StatusCodes.Status400BadRequest,
        };
        return await problems.TryWriteAsync(
            new ProblemDetailsContext
            {
                HttpContext = httpContext,
                ProblemDetails = details,
                Exception = exception,
            }
        );
    }
}
