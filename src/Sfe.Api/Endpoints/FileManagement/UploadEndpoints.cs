using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Otools.Net.Sfe.Api.Endpoints.Browsing;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Api.Security.ServedFiles;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.Files.ChunkedUploads;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.Jobs;
using Otools.Net.Sfe.Core.Files.TrashBin;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.FileManagement;

/// <summary>
/// Resumable uploads (agents/docs/features/uploads.md): check the names, start, send chunks at the offset the server
/// has, finish. Unfinished uploads are listed for their owner (to go on after a reload) and, with `settings.files`,
/// for the space's administrators.
/// </summary>
public static class UploadEndpoints
{
    /// <summary>Names one check may carry (a folder upload sends its files in several).</summary>
    public const int MaxCheckNames = 1000;

    private static readonly string CheckUploadsDescription =
        $"Asked before uploading, so that the person decides about names taken (Replace, Skip, Keep both) "
        + $"before sending anything. At most {MaxCheckNames} names.";

    private static readonly string StartUploadDescription = $"""
        Checks the folder, the name (a path below the folder for a folder upload: its folders are made at the
        finish), the size (`Files:Uploads:MaxFileSizeMegabytes`, the free space kept) and answers the upload
        (201) with its `id`. Then `PUT /<id>?offset=` sends the bytes in chunks of at most
        {Uploads.MaxChunkBytes / 1024 / 1024} MB, and `POST /<id>/finish` puts the file in the folder.
        """;

    private static readonly string SendUploadChunkDescription = $"""
        `offset` must be the bytes the server has: another one answers 409 with the upload, to resend from
        there (a reply lost on the way). A chunk passing the size, or {Uploads.MaxChunkBytes / 1024 / 1024} MB,
        is refused (400). With `Content-Digest: sha-256=:…:` (RFC 9530) the bytes are checked against it
        before they count: a chunk that doesn't match is dropped (400 `chunk-digest`), send it again; a digest
        that can't be read is refused (400). Answers the upload.
        """;

    private static readonly string FinishUploadDescription = $"""
        `conflicts` says what to do when the name is taken: `ask` (409 `{FileEndpoints.ExistsType}`, to ask and
        finish again), `replace` (the file there goes to the trash; needs the right to delete there), `skip`
        (the upload is removed, 204), `keepBoth` (` (2)` added). Answers the new file as listings show it.
        """;

    /// <summary>Maps the upload routes (<c>/files/uploads</c>…).</summary>
    public static RouteGroupBuilder MapUploadEndpoints(this RouteGroupBuilder api)
    {
        var uploads = api.MapGroup("/files/uploads").WithTags("Files");

        uploads
            .MapPost("/check", CheckAsync)
            .RequireRight(Rights.UploadFiles)
            .FolderScoped("files.upload at the folder; names taken are told whether the caller sees them or not")
            .WithName("CheckUploads")
            .WithSummary("Which of these names are already taken in the folder.")
            .WithDescription(CheckUploadsDescription);
        uploads
            .MapPost("", Start)
            .RequireRight(Rights.UploadFiles)
            .FolderScoped("files.upload at the folder and at each folder a folder upload makes")
            .WithName("StartUpload")
            .WithSummary("Starts an upload.")
            .WithDescription(StartUploadDescription);
        uploads
            .MapGet("", ListAsync)
            .RequireRight(Rights.UploadFiles, Rights.FileSettings)
            .NotLibraryPaths()
            .WithName("ListUploads")
            .WithSummary("The caller's unfinished uploads; with `all` (right `settings.files`), everyone's.");
        uploads
            .MapGet("/{id:regex(^[0-9a-f]{{32}}$)}", GetAsync)
            .RequireRight(Rights.UploadFiles)
            .NotLibraryPaths()
            .WithName("GetUpload")
            .WithSummary("One of the caller's unfinished uploads: how much the server has.");
        uploads
            .MapPut("/{id:regex(^[0-9a-f]{{32}}$)}", AppendAsync)
            .RequireRight(Rights.UploadFiles)
            .NotLibraryPaths()
            .RequireRateLimiting(RequestLimits.Chunks)
            .WithMetadata(new RequestSizeLimitAttribute(Uploads.MaxChunkBytes + 1))
            .WithName("SendUploadChunk")
            .WithSummary("Appends a chunk (the body) at `offset`.")
            .WithDescription(SendUploadChunkDescription);
        uploads
            .MapPost("/{id:regex(^[0-9a-f]{{32}}$)}/finish", Finish)
            .RequireRight(Rights.UploadFiles)
            .FolderScoped("files.upload again (it may have changed), files.delete at a file replaced")
            .WithName("FinishUpload")
            .WithSummary("Puts a fully sent upload into its folder.")
            .WithDescription(FinishUploadDescription);
        uploads
            .MapDelete("/{id:regex(^[0-9a-f]{{32}}$)}", CancelAsync)
            .RequireRight(Rights.UploadFiles, Rights.FileSettings)
            .NotLibraryPaths()
            .WithName("CancelUpload")
            .WithSummary(
                "Cancels an unfinished upload (the caller's, or anyone's with `settings.files`): "
                    + "what it received is removed."
            );

        return api;
    }

    private static async Task<Results<Ok<UploadCheck>, NotFound, ForbidHttpResult, ValidationProblem>> CheckAsync(
        [AsParameters] UploadServices services,
        Trash trash,
        UploadCheckRequest request
    )
    {
        var (_, paths, serverFiles, work, current, _, _) = services;
        var state = await current.GetAsync();
        if (request.Names is not { Count: > 0 and <= MaxCheckNames } names)
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["names"] = [$"Name 1 to {MaxCheckNames} files."] }
            );
        }

        if (state.Check(paths, request.Target, Rights.UploadFiles) is var verdict and not PathVerdict.Allowed)
            return verdict == PathVerdict.Forbidden ? TypedResults.Forbid() : TypedResults.NotFound();
        if (
            !paths.TryResolve(request.Target, out var folder)
            || !Directory.Exists(folder)
            || FileEndpoints.ProtectedFromWrites(folder, serverFiles, work)
        )
        {
            return TypedResults.NotFound();
        }

        var existing = names
            .Where(name =>
                !string.IsNullOrEmpty(name)
                && !name.Split('/', '\\').Any(s => s is "" or "." or "..")
                && Path.Join(folder, name.Replace('\\', '/')) is var full
                && (File.Exists(full) || Directory.Exists(full))
            )
            .Distinct(StringComparer.Ordinal)
            .ToList();
        return TypedResults.Ok(
            new UploadCheck(
                existing,
                state.Check(
                    paths,
                    request.Target,
                    trash.AlwaysPermanent ? Rights.DeletePermanently : Rights.DeleteFiles
                ) == PathVerdict.Allowed
            )
        );
    }

    private static async Task<
        Results<Created<UploadInfo>, ProblemHttpResult, ValidationProblem, NotFound, ForbidHttpResult>
    > Start([AsParameters] UploadServices services, UploadStart request, CancellationToken cancellationToken)
    {
        var (uploads, paths, serverFiles, work, current, _, _) = services;
        var state = await current.GetAsync();
        var result = await uploads.StartAsync(
            request,
            Actor(state),
            new UploadAccess(state, paths, serverFiles, work),
            cancellationToken
        );
        return result.Status switch
        {
            FileOperationStatus.Done => TypedResults.Created(
                ApiRoutes.Link($"files/uploads/{result.Upload!.Id}"),
                result.Upload
            ),
            FileOperationStatus.NotFound => TypedResults.NotFound(),
            FileOperationStatus.Forbidden => TypedResults.Forbid(),
            FileOperationStatus.Invalid => TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["name"] = [result.Message!] }
            ),
            // Too many unfinished uploads: not a 409, which the client reads as a state.
            FileOperationStatus.Conflict => TypedResults.Problem(
                result.Message,
                statusCode: StatusCodes.Status429TooManyRequests
            ),
            _ => TypedResults.Problem(result.Message, statusCode: StatusCodes.Status507InsufficientStorage),
        };
    }

    private static async Task<Results<Ok<IReadOnlyList<UploadInfo>>, ForbidHttpResult>> ListAsync(
        Uploads uploads,
        CurrentAccess current,
        bool all = false
    )
    {
        var state = await current.GetAsync();
        if (all ? !state.Has(Rights.FileSettings) : !state.Has(Rights.UploadFiles))
            return TypedResults.Forbid();
        return TypedResults.Ok(uploads.List(state.User?.Id, all));
    }

    private static async Task<Results<Ok<UploadInfo>, NotFound>> GetAsync(
        Uploads uploads,
        CurrentAccess current,
        string id
    ) =>
        Mine(uploads.Find(id), await current.GetAsync()) is { } upload
            ? TypedResults.Ok(upload)
            : TypedResults.NotFound();

    private static async Task<Results<Ok<UploadInfo>, NotFound, Conflict<UploadInfo>, ProblemHttpResult>> AppendAsync(
        [AsParameters] UploadServices services,
        HttpRequest request,
        string id,
        long offset,
        CancellationToken cancellationToken
    )
    {
        var (uploads, _, _, _, current, chunks, _) = services;
        if (Mine(uploads.Find(id), await current.GetAsync()) is null)
            return TypedResults.NotFound();
        if (!ChunkDigest.TryParse(request.Headers[ChunkDigest.Header], out var sha256))
            return DigestUnreadable();
        var result = await chunks.AppendAsync(id, offset, request.Body, cancellationToken, sha256);
        return result.Status switch
        {
            FileOperationStatus.Done => TypedResults.Ok(result.Upload!),
            FileOperationStatus.Conflict => TypedResults.Conflict(result.Upload!),
            FileOperationStatus.NotFound => TypedResults.NotFound(),
            _ when result.Damaged => Damaged(),
            FileOperationStatus.Failed => TypedResults.Problem(
                result.Message,
                statusCode: StatusCodes.Status507InsufficientStorage
            ),
            _ => TypedResults.Problem(result.Message, statusCode: StatusCodes.Status400BadRequest),
        };
    }

    private static async Task<
        Results<Ok<LibraryItem>, NoContent, NotFound, ProblemHttpResult, ValidationProblem>
    > Finish(
        [AsParameters] UploadServices services,
        [AsParameters] ItemIndex index,
        string id,
        UploadFinish? request,
        CancellationToken cancellationToken
    )
    {
        var (uploads, paths, serverFiles, work, current, _, finisher) = services;
        var state = await current.GetAsync();
        if (Mine(uploads.Find(id), state) is null)
            return TypedResults.NotFound();
        var result = await finisher.FinishAsync(
            id,
            request?.Conflicts ?? ConflictChoice.Ask,
            Actor(state),
            new UploadAccess(state, paths, serverFiles, work),
            cancellationToken
        );
        return result.Status switch
        {
            FileOperationStatus.Done => TypedResults.Ok(await index.AttachAsync(result.Item!, cancellationToken)),
            FileOperationStatus.Skipped => TypedResults.NoContent(),
            FileOperationStatus.NotFound => TypedResults.NotFound(),
            FileOperationStatus.Invalid => TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["name"] = [result.Message!] }
            ),
            FileOperationStatus.Forbidden => TypedResults.Problem(
                result.Message,
                statusCode: StatusCodes.Status403Forbidden
            ),
            FileOperationStatus.Exists => TypedResults.Problem(
                result.Message,
                statusCode: StatusCodes.Status409Conflict,
                type: FileEndpoints.ExistsType
            ),
            FileOperationStatus.ScanRunning => TypedResults.Problem(
                result.Message,
                statusCode: StatusCodes.Status409Conflict,
                type: FileEndpoints.ScanRunningType
            ),
            _ => TypedResults.Problem(result.Message, statusCode: StatusCodes.Status500InternalServerError),
        };
    }

    private static async Task<Results<NoContent, NotFound>> CancelAsync(
        Uploads uploads,
        CurrentAccess current,
        string id
    )
    {
        var state = await current.GetAsync();
        var upload = uploads.Find(id);
        if (upload is null || (Mine(upload, state) is null && !state.Has(Rights.FileSettings)))
            return TypedResults.NotFound();
        uploads.Cancel(id, Actor(state));
        return TypedResults.NoContent();
    }

    /// <summary>
    /// The upload when it is the caller's (visitors without an account have none: they can't have the right).
    /// </summary>
    private static UploadInfo? Mine(UploadInfo? upload, AccessState state) =>
        upload is not null && state.User is { } user && upload.OwnerId == user.Id && state.Has(Rights.UploadFiles)
            ? upload
            : null;

    private static FileActor Actor(AccessState state) =>
        new(state.User?.Id, state.User is { } user ? user.DisplayName ?? user.UserName : "A visitor");

    /// <summary>The caller's access in this request.</summary>
    private sealed class UploadAccess(AccessState state, LibraryPaths paths, ServerFiles serverFiles, WorkFolder work)
        : IUploadAccess
    {
        public Task<bool> MayAsync(string path, string right) =>
            Task.FromResult(state.Check(paths, path, right) == PathVerdict.Allowed);

        public bool IsProtected(string fullPath) => FileEndpoints.ProtectedFromWrites(fullPath, serverFiles, work);
    }

    /// <summary>400 `chunk-digest`: the chunk's bytes don't match its digest; nothing of it was kept.</summary>
    internal static ProblemHttpResult Damaged() =>
        TypedResults.Problem(
            ChunkDigest.Mismatch,
            statusCode: StatusCodes.Status400BadRequest,
            type: ProblemTypes.ChunkDigest
        );

    internal static ProblemHttpResult DigestUnreadable() =>
        TypedResults.Problem(
            $"The {ChunkDigest.Header} header's sha-256 can't be read.",
            statusCode: StatusCodes.Status400BadRequest
        );
}
