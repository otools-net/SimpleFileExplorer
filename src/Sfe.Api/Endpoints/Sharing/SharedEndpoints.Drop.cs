using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Otools.Net.Sfe.Api.Endpoints.FileManagement;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Core.Files.ChunkedUploads;

namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>Files guests send through a drop link (routes of <see cref="SharedEndpoints"/>).</summary>
public static partial class SharedEndpoints
{
    private const string UploadId = "{uploadId:regex(^[0-9a-f]{{32}}$)}";

    private static readonly string StartDropDescription = $"""
        Only for a drop link (guests send files and see nothing of its folder). One file name, no folder. The file
        must fit the link's largest file (`maxFileBytes` of the summary) and what is left of its total (409
        `drop-full`), counting the files being sent at their full size. Answers the upload (201); then
        `PUT uploads/<id>?offset=` sends its bytes in chunks of at most {Uploads.MaxChunkBytes / 1024 / 1024} MB and
        `POST uploads/<id>/finish` puts it in the folder. At most {SharedDrops.MaxUnfinished} files of a link are sent
        at once (429).
        """;

    private const string DropChunkDescription = """
        As `files/uploads/{id}` for an account: `offset` must be the bytes the server has (409 with the upload
        otherwise); `Content-Digest: sha-256=:…:` checks the chunk (400 `chunk-digest` when it doesn't match).
        """;

    private const string FinishDropDescription = """
        Puts the file, fully sent, into the link's folder. A name already there is kept as both (the new file gets
        another name), and the answer is the same either way: guests never learn which names the folder holds.
        """;

    private static void MapDrop(RouteGroupBuilder shared)
    {
        shared
            .MapPost("/{id:long}/uploads", StartDropAsync)
            .RequireRateLimiting(SharedLimits.Drop)
            .WithName("StartPublicShareUpload")
            .WithSummary("Starts sending a file through a drop link.")
            .WithDescription(StartDropDescription);
        shared
            .MapPut($"/{{id:long}}/uploads/{UploadId}", AppendDropAsync)
            .RequireRateLimiting(SharedLimits.DropChunks)
            .WithMetadata(new RequestSizeLimitAttribute(Uploads.MaxChunkBytes + 1))
            .WithName("SendPublicShareUploadChunk")
            .WithSummary("Appends a chunk (the body) at `offset` to a file sent through a drop link.")
            .WithDescription(DropChunkDescription);
        shared
            .MapPost($"/{{id:long}}/uploads/{UploadId}/finish", FinishDropAsync)
            .RequireRateLimiting(SharedLimits.Drop)
            .WithName("FinishPublicShareUpload")
            .WithSummary("Puts a file sent through a drop link into its folder.")
            .WithDescription(FinishDropDescription);
        shared
            .MapDelete($"/{{id:long}}/uploads/{UploadId}", CancelDropAsync)
            .RequireRateLimiting(SharedLimits.Drop)
            .WithName("CancelPublicShareUpload")
            .WithSummary("Stops sending a file through a drop link: what the server received is removed.");
    }

    private static async Task<Results<Created<SharedUpload>, ProblemHttpResult>> StartDropAsync(
        [AsParameters] SharedServices services,
        SharedDrops drops,
        long id,
        SharedDropStart input
    )
    {
        if (await services.Gate.PassedAsync(services.Context, id, SharedUse.Drop) is not { } scope)
            return SharedProblems.Gone();
        var answer = await drops.StartAsync(scope, input, services.Context.RequestAborted);
        return answer is { Outcome: DropOutcome.Done, Upload: { } upload }
            ? TypedResults.Created((string?)null, GuestView(upload))
            : DropProblem(answer);
    }

    private static async Task<Results<Ok<SharedUpload>, Conflict<SharedUpload>, ProblemHttpResult>> AppendDropAsync(
        [AsParameters] SharedServices services,
        SharedDrops drops,
        long id,
        string uploadId,
        long offset
    )
    {
        var request = services.Context.Request;
        if (await services.Gate.PassedAsync(services.Context, id, SharedUse.Drop) is not { } scope)
            return SharedProblems.Gone();
        if (!ChunkDigest.TryParse(request.Headers[ChunkDigest.Header], out var sha256))
            return UploadEndpoints.DigestUnreadable();
        var chunk = new DropChunk(uploadId, offset, request.Body, sha256);
        var answer = await drops.AppendAsync(scope, chunk, services.Context.RequestAborted);
        return answer switch
        {
            { Outcome: DropOutcome.Done, Upload: { } upload } => TypedResults.Ok(GuestView(upload)),
            { Outcome: DropOutcome.Elsewhere, Upload: { } upload } => TypedResults.Conflict(GuestView(upload)),
            _ => DropProblem(answer),
        };
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> FinishDropAsync(
        [AsParameters] SharedServices services,
        SharedDrops drops,
        long id,
        string uploadId
    )
    {
        if (await services.Gate.PassedAsync(services.Context, id, SharedUse.Drop) is not { } scope)
            return SharedProblems.Gone();
        var answer = await drops.FinishAsync(scope, uploadId, services.Context.RequestAborted);
        return answer.Outcome == DropOutcome.Done ? TypedResults.NoContent() : DropProblem(answer);
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> CancelDropAsync(
        [AsParameters] SharedServices services,
        SharedDrops drops,
        long id,
        string uploadId
    )
    {
        if (await services.Gate.PassedAsync(services.Context, id, SharedUse.Drop) is not { } scope)
            return SharedProblems.Gone();
        return drops.Cancel(scope, uploadId) ? TypedResults.NoContent() : SharedProblems.Gone();
    }

    /// <summary>An upload as its guest sees it: never its folder in the library nor who owns it.</summary>
    private static SharedUpload GuestView(UploadInfo upload) => new(upload.Id, upload.Size, upload.Received);

    private static ProblemHttpResult DropProblem(DropAnswer answer) =>
        answer.Outcome switch
        {
            DropOutcome.Busy => SharedProblems.DropBusy(),
            DropOutcome.Full => SharedProblems.DropFull(),
            DropOutcome.Damaged => UploadEndpoints.Damaged(),
            DropOutcome.TooLarge => SharedProblems.DropRefused(
                StatusCodes.Status413PayloadTooLarge,
                answer.Message!,
                ProblemTypes.TooLarge
            ),
            DropOutcome.Invalid => SharedProblems.DropRefused(StatusCodes.Status400BadRequest, answer.Message!),
            DropOutcome.NoRoom => SharedProblems.DropRefused(StatusCodes.Status507InsufficientStorage, answer.Message!),
            _ => SharedProblems.Gone(),
        };
}
