using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using Otools.Net.Sfe.Api.Endpoints.FileManagement;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Api.Security.ServedFiles;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Editing;
using Otools.Net.Sfe.Core.Files;
using Otools.Net.Sfe.Core.Files.TextFiles;
using Otools.Net.Sfe.Core.Files.TrashBin;
using Otools.Net.Sfe.Core.Paths;
using SaveImageResult = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.Ok<Otools.Net.Sfe.Api.Endpoints.Viewers.SavedImage>,
    Microsoft.AspNetCore.Http.HttpResults.NotFound,
    Microsoft.AspNetCore.Http.HttpResults.ValidationProblem,
    Microsoft.AspNetCore.Http.HttpResults.ProblemHttpResult
>;

namespace Otools.Net.Sfe.Api.Endpoints.Viewers;

/// <summary>
/// The picture editor's routes: a picture's version and rights, an edited picture saved as a new file or over its
/// original.
/// </summary>
public static class EditorEndpoints
{
    private static readonly string SaveEditedImageDescription = $"""
        The body is the edited picture itself, as the web client's editor encoded it: JPEG, PNG or WebP (at most
        {EditedImages.MaxBytes / 1024 / 1024} MB; the format is read from its bytes, not from `Content-Type`).
        `path` is the original. With `place=output` (the default), the new file goes to `Editor:OutputFolder`
        under the original's own folders (`Photos/2024/beach.jpg` → `Edited/Photos/2024/beach.jpg`), or next to
        the original as `beach (edited).jpg` when the setting is empty or the original is already in that folder.
        With `place=beside`, it goes next to the original. An existing name gets ` (2)`, ` (3)`... The file is
        indexed at once. Answers 201 with its path and size in pixels.
        """;

    private static readonly string SaveEditedImageOverDescription = $"""
        The body is the edited picture, in the original's own format (JPEG, PNG or WebP; 400 otherwise: save a
        copy instead). Needs `If-Match` with the version the editor started from (`*`: whatever is there now):
        428 (`{TextEndpoints.VersionRequiredType}`) without it, 412 (`{TextEndpoints.ChangedType}`) when the
        picture changed meanwhile. The previous version goes to the trash at the first save of an editing
        `session` (not in a space that always deletes for good); the picture keeps its tags. 409 for a link
        (`{TextEndpoints.IsLinkType}`), a read-only file (`{TextEndpoints.ReadOnlyType}`) or a scan running
        (`{FileEndpoints.ScanRunningType}`). Answers the picture's size in pixels, its new version (also the
        ETag) and time.
        """;

    /// <summary>Maps the editor routes (<c>/editor/images</c>…).</summary>
    public static RouteGroupBuilder MapEditorEndpoints(this RouteGroupBuilder api)
    {
        api.MapPost("/editor/images", SaveImageAsync)
            .RequireRateLimiting(RequestLimits.Upload)
            .RequireRight(Rights.EditImages)
            .FolderScoped("files.view at the original, files.edit at the folder the new file goes to")
            // Room for a large lossless picture (Kestrel's default stops at 30 MB); the service checks the size again.
            .WithMetadata(new RequestSizeLimitAttribute(EditedImages.MaxBytes + 1))
            .WithName("SaveEditedImage")
            .WithTags("Editor")
            .WithSummary("Saves an edited picture as a new file of the library; the original is never changed.")
            .WithDescription(SaveEditedImageDescription);
        api.MapGet("/editor/images/access", AccessAsync)
            .RequireRight(Rights.EditImages)
            .FolderScoped(
                "files.view at the picture; overwrite says whether saving over it is allowed, copyPlaces where a copy "
                    + "may go"
            )
            .WithName("EditedImageAccess")
            .WithTags("Editor")
            .WithSummary("The picture's version, and whether the caller may save the edited picture over it.");
        api.MapPut("/editor/images", SaveOverAsync)
            .RequireRateLimiting(RequestLimits.Upload)
            .RequireRight(Rights.EditImages)
            .FolderScoped(
                "files.view at the picture, files.edit at its folder, and the rule of move/copy's Replace "
                    + "(files.delete or files.deletePermanently at it and its folder, files.createFiles at its folder)"
            )
            .WithMetadata(new RequestSizeLimitAttribute(EditedImages.MaxBytes + 1))
            .WithName("SaveEditedImageOver")
            .WithTags("Editor")
            .WithSummary("Saves an edited picture over the original.")
            .WithDescription(SaveEditedImageOverDescription);

        return api;
    }

    private static async Task<Results<Created<EditedImage>, ProblemHttpResult>> SaveImageAsync(
        [AsParameters] EditorServices services,
        HttpRequest request,
        CancellationToken cancellationToken,
        string? path = null,
        string? place = null
    )
    {
        var (editor, _, _, paths, serverFiles, work, current, _) = services;
        if (PlaceOf(place) is not { } copyPlace)
        {
            return TypedResults.Problem(
                "Say where the copy goes: output (the folder for edited pictures) or beside (next to the original).",
                statusCode: StatusCodes.Status400BadRequest
            );
        }

        var state = await current.GetAsync();
        if (state.Check(paths, path, Rights.ViewFiles) != PathVerdict.Allowed)
            return OriginalNotFound();
        // The new file goes to a folder of its own (Editor:OutputFolder): its files must be the subject's to change.
        var folder = LibraryPaths.NormalizeRelative(path) is { } source ? editor.TargetFolder(source, copyPlace) : null;
        if (folder is not null && state.Check(paths, folder, Rights.EditImages) != PathVerdict.Allowed)
        {
            return TypedResults.Problem(
                "You may not add files to the folder the edited picture would go to.",
                statusCode: StatusCodes.Status403Forbidden
            );
        }

        if (
            folder is not null
            && paths.TryResolve(folder, out var folderFull)
            && FileEndpoints.ProtectedFromWrites(folderFull, serverFiles, work)
        )
        {
            return TypedResults.Problem(
                "The folder the edited picture would go to is not one SFE writes to (its own files, "
                    + "or a link leaving the library).",
                statusCode: StatusCodes.Status403Forbidden
            );
        }

        var result = await editor.SaveAsync(path, request.Body, copyPlace, cancellationToken);
        return result.Outcome switch
        {
            EditedImageOutcome.Saved => TypedResults.Created((string?)null, result.Image!),
            EditedImageOutcome.SourceNotFound => TypedResults.Problem(
                result.Message,
                statusCode: StatusCodes.Status404NotFound
            ),
            EditedImageOutcome.TooLarge => TypedResults.Problem(
                result.Message,
                statusCode: StatusCodes.Status413PayloadTooLarge
            ),
            EditedImageOutcome.InvalidImage => TypedResults.Problem(
                result.Message,
                statusCode: StatusCodes.Status400BadRequest
            ),
            // Not a 409: the client takes those as answers carrying the current state.
            _ => TypedResults.Problem(result.Message, statusCode: StatusCodes.Status500InternalServerError),
        };
    }

    private static ProblemHttpResult OriginalNotFound() =>
        TypedResults.Problem("The original picture was not found.", statusCode: StatusCodes.Status404NotFound);

    private static async Task<Results<Ok<EditedImageAccess>, NotFound>> AccessAsync(
        [AsParameters] EditorServices services,
        string? path,
        CancellationToken cancellationToken
    )
    {
        var (_, content, trash, paths, serverFiles, work, current, context) = services;
        var state = await current.GetAsync();
        if (
            Picture(paths, serverFiles, work, path) is not (var full, var canonical)
            || state.Check(paths, canonical, Rights.ViewFiles) != PathVerdict.Allowed
            || await content.VersionAsync(full, null, cancellationToken) is not { } version
        )
        {
            return TypedResults.NotFound();
        }

        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers.ETag = new EntityTagHeaderValue($"\"{version.Token}\"").ToString();
        var mayOverwrite =
            MayOverwrite(state, paths, trash, canonical) && !FileEndpoints.ProtectedFromWrites(full, serverFiles, work);
        var places = CopyPlaces(services, state, canonical);
        return TypedResults.Ok(new EditedImageAccess(version.Token, mayOverwrite, trash.AlwaysPermanent, places));
    }

    /// <summary>`place` read: output when it is left out; null when it is neither word.</summary>
    private static EditedImagePlace? PlaceOf(string? place) =>
        place?.ToLowerInvariant() switch
        {
            null or "" or "output" => EditedImagePlace.Output,
            "beside" => EditedImagePlace.Beside,
            _ => null,
        };

    /// <summary>Where the caller may save a copy of <paramref name="picture"/>: the output folder, beside it.</summary>
    private static EditedImageCopyPlaces CopyPlaces(EditorServices services, AccessState state, string picture)
    {
        var (editor, _, _, paths, serverFiles, work, _, _) = services;
        bool MayWrite(string? folder) =>
            folder is not null
            && state.Check(paths, folder, Rights.EditImages) == PathVerdict.Allowed
            && paths.TryResolve(folder, out var full)
            && !FileEndpoints.ProtectedFromWrites(full, serverFiles, work);
        var output = editor.TargetFolder(picture);
        var beside = editor.TargetFolder(picture, EditedImagePlace.Beside);
        var oneFolder = output is not null && string.Equals(output, beside, LibraryPaths.PathComparison);
        return new EditedImageCopyPlaces(oneFolder ? null : output, MayWrite(output), MayWrite(beside));
    }

    private static async Task<SaveImageResult> SaveOverAsync(
        [AsParameters] EditorServices services,
        string? path,
        string? session,
        CancellationToken cancellationToken
    )
    {
        var (editor, _, trash, paths, serverFiles, work, current, context) = services;
        var state = await current.GetAsync();
        if (
            Picture(paths, serverFiles, work, path) is not (var full, var canonical)
            || state.Check(paths, canonical, Rights.ViewFiles) != PathVerdict.Allowed
        )
        {
            return TypedResults.NotFound();
        }

        if (!MayOverwrite(state, paths, trash, canonical) || FileEndpoints.ProtectedFromWrites(full, serverFiles, work))
        {
            return TypedResults.Problem(
                "You may not save over this picture: save a copy instead.",
                statusCode: StatusCodes.Status403Forbidden
            );
        }

        if (TextEndpoints.IfMatch(context.Request) is not { } ifMatch)
        {
            return TypedResults.Problem(
                "Say which version of the picture is being saved over (If-Match).",
                statusCode: StatusCodes.Status428PreconditionRequired,
                type: TextEndpoints.VersionRequiredType
            );
        }

        if (session is null || !TextEndpoints.SessionPattern().IsMatch(session))
            return TextEndpoints.SessionNeeded();

        var result = await editor.SaveOverAsync(
            canonical,
            context.Request.Body,
            new OverwriteRequest(ifMatch, session, KeepPrevious: !trash.AlwaysPermanent, FileEndpoints.Actor(state)),
            cancellationToken
        );
        return result.Outcome == EditedImageOutcome.Saved ? SavedOver(result, context.Response) : NotSavedOver(result);
    }

    /// <summary>The picture saved over: its size in pixels, its new version (also the ETag) and time.</summary>
    private static Ok<SavedImage> SavedOver(EditedImageResult result, HttpResponse response)
    {
        var (image, version) = (result.Image!, result.Written!.Version!);
        response.Headers.ETag = new EntityTagHeaderValue($"\"{version.Token}\"").ToString();
        return TypedResults.Ok(
            new SavedImage(
                image.Path,
                image.Width,
                image.Height,
                image.Size,
                version.Token,
                version.Modified,
                result.Written.TrashId
            )
        );
    }

    /// <summary>Why the picture was not saved over, as the route answers it.</summary>
    private static SaveImageResult NotSavedOver(EditedImageResult result) =>
        (result.Outcome, result.Written?.Status) switch
        {
            (EditedImageOutcome.SourceNotFound, _) or (_, OverwriteStatus.NotFound) => TypedResults.NotFound(),
            (EditedImageOutcome.TooLarge, _) => TypedResults.Problem(
                result.Message,
                statusCode: StatusCodes.Status413PayloadTooLarge
            ),
            (EditedImageOutcome.InvalidImage or EditedImageOutcome.OtherFormat, _) => TypedResults.Problem(
                result.Message,
                statusCode: StatusCodes.Status400BadRequest
            ),
            (_, OverwriteStatus.Changed) => TypedResults.Problem(
                result.Message,
                statusCode: StatusCodes.Status412PreconditionFailed,
                type: TextEndpoints.ChangedType,
                extensions: new Dictionary<string, object?> { ["version"] = result.Written!.Version?.Token }
            ),
            (_, OverwriteStatus.IsLink) => Conflict(result.Message, TextEndpoints.IsLinkType),
            (_, OverwriteStatus.ReadOnly) => Conflict(result.Message, TextEndpoints.ReadOnlyType),
            (_, OverwriteStatus.ScanRunning) => Conflict(result.Message, FileEndpoints.ScanRunningType),
            (_, OverwriteStatus.OverQuota) => TypedResults.Problem(
                result.Message,
                statusCode: StatusCodes.Status507InsufficientStorage
            ),
            _ => TypedResults.Problem(result.Message, statusCode: StatusCodes.Status500InternalServerError),
        };

    private static ProblemHttpResult Conflict(string? message, string type) =>
        TypedResults.Problem(message, statusCode: StatusCodes.Status409Conflict, type: type);

    /// <summary>
    /// A file of the library (not the server's own files nor the work folder): where it is, its canonical path.
    /// </summary>
    private static (string Full, string Canonical)? Picture(
        LibraryPaths paths,
        ServerFiles serverFiles,
        WorkFolder work,
        string? path
    ) =>
        paths.TryResolve(path, out var full)
        && paths.ToRelative(full) is { Length: > 0 } canonical
        && File.Exists(full)
        && !FileEndpoints.Protected(full, serverFiles, work)
        && !FileEndpoints.Protected(Path.GetDirectoryName(full)!, serverFiles, work)
            ? (full, canonical)
            : null;

    /// <summary>
    /// Saving over: a format the editor writes, files.edit at its folder, and the rule of Replace (as text files).
    /// </summary>
    private static bool MayOverwrite(AccessState state, LibraryPaths paths, Trash trash, string canonical)
    {
        var parent = canonical.LastIndexOf('/') is var slash and >= 0 ? canonical[..slash] : string.Empty;
        return EditedImages.SavesInPlace(canonical)
            && state.Check(paths, parent, Rights.EditImages) == PathVerdict.Allowed
            && TextEndpoints.AccessTo(state, paths, trash, canonical).Overwrite;
    }
}
