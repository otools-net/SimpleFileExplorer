using Microsoft.AspNetCore.Http.HttpResults;

namespace Otools.Net.Sfe.Api.Endpoints.SyncJobs;

/// <summary>Why the run route refused a scheduled run, in words for the task history ("Not run. …").</summary>
internal static class SyncRefusals
{
    public static string Describe(IResult answer) =>
        answer switch
        {
            ProblemHttpResult { ProblemDetails: var problem } => Sentence(problem.Detail ?? problem.Title),
            ValidationProblem { ProblemDetails.Errors: var errors } => Sentence(
                errors.Values.SelectMany(messages => messages).FirstOrDefault()
            ),
            NotFound => "A folder or a connection of the job is gone, or hidden from its owner.",
            ForbidHttpResult => "Its owner may no longer copy files there.",
            IStatusCodeHttpResult { StatusCode: var status } => $"Refused ({status}).",
            _ => "Refused.",
        };

    private static string Sentence(string? text) => string.IsNullOrWhiteSpace(text) ? "Refused." : text;
}
