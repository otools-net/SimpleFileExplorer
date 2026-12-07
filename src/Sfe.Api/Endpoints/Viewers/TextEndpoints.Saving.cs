using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Net.Http.Headers;
using Otools.Net.Sfe.Api.Endpoints.Browsing;
using Otools.Net.Sfe.Api.Endpoints.FileManagement;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.TextFiles;
using Otools.Net.Sfe.Core.Library;
using SaveTextResult = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.Ok<Otools.Net.Sfe.Api.Endpoints.Viewers.SavedText>,
    Microsoft.AspNetCore.Http.HttpResults.NotFound,
    Microsoft.AspNetCore.Http.HttpResults.ForbidHttpResult,
    Microsoft.AspNetCore.Http.HttpResults.ValidationProblem,
    Microsoft.AspNetCore.Http.HttpResults.ProblemHttpResult
>;

namespace Otools.Net.Sfe.Api.Endpoints.Viewers;

/// <summary>Saving text files: over the file itself, or as a copy beside it.</summary>
public static partial class TextEndpoints
{
    private static async Task<SaveTextResult> SaveAsync(
        [AsParameters] TextServices services,
        string? path,
        SaveTextRequest request,
        CancellationToken cancellationToken
    )
    {
        var (content, trash, paths, _, _, current, context, _) = services;
        var state = await current.GetAsync();
        if (
            !paths.TryResolve(path, out var full)
            || paths.ToRelative(full) is not { Length: > 0 } canonical
            || !File.Exists(full)
        )
        {
            return TypedResults.NotFound();
        }

        if (SaveOverRefusal(services, state, path, full, canonical) is { } refused)
            return refused;

        if (IfMatch(context.Request) is not { } ifMatch)
        {
            return TypedResults.Problem(
                "Say which version of the file is being saved over (If-Match).",
                statusCode: StatusCodes.Status428PreconditionRequired,
                type: VersionRequiredType
            );
        }

        if (request.Session is not { } session || !SessionPattern().IsMatch(session))
            return SessionNeeded();
        if (Encode(request.Text, request.Encoding, request.LineEnding) is not { } bytes)
            return EncodingProblem(request.Text, request.Encoding, request.LineEnding);
        if (bytes.Length > MaxBytes)
            return TooLargeToSave();

        var result = await content.OverwriteAsync(
            canonical,
            bytes,
            new OverwriteRequest(ifMatch, session, KeepPrevious: !trash.AlwaysPermanent, FileEndpoints.Actor(state)),
            cancellationToken
        );
        return Saved(result, context.Response);
    }

    /// <summary>
    /// Why the caller may not save over the file: a place SFE doesn't write to (404, logged), no right to see it, or
    /// not the rights of move/copy's Replace.
    /// </summary>
    private static SaveTextResult? SaveOverRefusal(
        TextServices services,
        AccessState state,
        string? path,
        string full,
        string canonical
    )
    {
        var (_, trash, paths, serverFiles, work, _, _, loggers) = services;
        if (
            FileEndpoints.ProtectedFromWrites(full, serverFiles, work)
            || FileEndpoints.ProtectedFromWrites(Path.GetDirectoryName(full)!, serverFiles, work)
        )
        {
            FileEndpoints.Refused(
                PathVerdict.NotFound,
                new(state, path, "save over"),
                paths,
                loggers,
                protectedPlace: true
            );
            return TypedResults.NotFound();
        }
        if (state.Check(paths, canonical, Rights.ViewFiles) is var verdict and not PathVerdict.Allowed)
            return verdict == PathVerdict.NotFound ? TypedResults.NotFound() : TypedResults.Forbid();
        if (AccessTo(state, paths, trash, canonical).Overwrite)
            return null;
        return TypedResults.Problem(
            "You may not save over this file: save a copy instead.",
            statusCode: StatusCodes.Status403Forbidden
        );
    }

    /// <summary>What a save over the file answers: its new version (also the ETag), or why it was not saved.</summary>
    private static SaveTextResult Saved(OverwriteResult result, HttpResponse response)
    {
        if (result.Status == OverwriteStatus.Done)
        {
            var version = result.Version!;
            response.Headers.ETag = new EntityTagHeaderValue($"\"{version.Token}\"").ToString();
            return TypedResults.Ok(new SavedText(version.Token, version.Size, version.Modified, result.TrashId));
        }

        return result.Status switch
        {
            OverwriteStatus.NotFound => TypedResults.NotFound(),
            OverwriteStatus.Changed => TypedResults.Problem(
                result.Message,
                statusCode: StatusCodes.Status412PreconditionFailed,
                type: ChangedType,
                extensions: new Dictionary<string, object?> { ["version"] = result.Version?.Token }
            ),
            OverwriteStatus.IsLink => Conflict(result.Message, IsLinkType),
            OverwriteStatus.ReadOnly => Conflict(result.Message, ReadOnlyType),
            OverwriteStatus.ScanRunning => Conflict(result.Message, FileEndpoints.ScanRunningType),
            OverwriteStatus.OverQuota => TypedResults.Problem(
                result.Message,
                statusCode: StatusCodes.Status507InsufficientStorage
            ),
            _ => TypedResults.Problem(result.Message, statusCode: StatusCodes.Status500InternalServerError),
        };
    }

    private static ProblemHttpResult Conflict(string? message, string type) =>
        TypedResults.Problem(message, statusCode: StatusCodes.Status409Conflict, type: type);

    /// <summary>The answer when the editing session is missing or not one SFE makes.</summary>
    internal static ValidationProblem SessionNeeded() =>
        TypedResults.ValidationProblem(
            new Dictionary<string, string[]>
            {
                ["session"] = ["An editing session (letters, digits and dashes) is needed."],
            }
        );

    private static ProblemHttpResult TooLargeToSave() =>
        TypedResults.Problem(
            $"The text is too large to be saved here (more than {MaxBytes / (1024 * 1024)} MB).",
            statusCode: StatusCodes.Status413PayloadTooLarge,
            type: TooLargeType
        );

    private static async Task<
        Results<Ok<LibraryItem>, ValidationProblem, NotFound, ForbidHttpResult, ProblemHttpResult>
    > SaveCopy(
        FileOperations operations,
        [AsParameters] ItemIndex index,
        [AsParameters] TextServices services,
        CopyTextRequest request,
        CancellationToken cancellationToken
    )
    {
        var (_, _, paths, serverFiles, work, current, _, loggers) = services;
        var state = await current.GetAsync();
        if (state.Check(paths, request.Path, Rights.CreateFiles) is var verdict and not PathVerdict.Allowed)
            return FileEndpoints.Refused(verdict, new(state, request.Path, "save a file in"), paths, loggers);
        if (
            paths.TryResolve(request.Path, out var folder)
            && FileEndpoints.ProtectedFromWrites(folder, serverFiles, work)
        )
        {
            return FileEndpoints.Refused(
                PathVerdict.NotFound,
                new(state, request.Path, "save a file in"),
                paths,
                loggers,
                protectedPlace: true
            );
        }

        if (Encode(request.Text, request.Encoding, request.LineEnding) is not { } bytes)
            return EncodingProblem(request.Text, request.Encoding, request.LineEnding);
        if (bytes.Length > MaxBytes)
            return TooLargeToSave();

        return await FileEndpoints.ResultAsync(
            await operations.CreateFileAsync(
                request.Path,
                request.Name,
                FileEndpoints.Actor(state),
                cancellationToken,
                bytes
            ),
            index,
            cancellationToken
        );
    }

    /// <summary>
    /// The bytes of the text, or null when it can't be encoded as asked (see <see cref="EncodingProblem"/>).
    /// </summary>
    private static byte[]? Encode(string? text, string? encoding, string? lineEnding) =>
        text is not null
        && encoding is not null
        && lineEnding is not null
        && TextCodec.Encodings.Contains(encoding)
        && TextCodec.LineEndings.Contains(lineEnding)
            ? TextCodec.Encode(text, encoding, lineEnding).Bytes
            : null;

    private static ProblemHttpResult EncodingProblem(string? text, string? encoding, string? lineEnding)
    {
        if (
            text is null
            || encoding is null
            || lineEnding is null
            || !TextCodec.Encodings.Contains(encoding)
            || !TextCodec.LineEndings.Contains(lineEnding)
        )
        {
            return TypedResults.Problem(
                $"The text, an encoding ({string.Join(", ", TextCodec.Encodings)}) and a line ending (lf, crlf, cr) "
                    + $"are needed.",
                statusCode: StatusCodes.Status400BadRequest
            );
        }

        var missing = TextCodec.Encode(text, encoding, lineEnding).Unrepresentable;
        return TypedResults.Problem(
            $"Some characters can't be written in {encoding}: {string.Join(" ", missing)}. Save it as UTF-8 instead.",
            statusCode: StatusCodes.Status422UnprocessableEntity,
            type: NotEncodableType,
            extensions: new Dictionary<string, object?> { ["characters"] = missing }
        );
    }
}
