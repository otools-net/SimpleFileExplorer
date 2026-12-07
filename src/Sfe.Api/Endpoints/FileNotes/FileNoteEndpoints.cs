using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Endpoints.MyAccount;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Notes;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.FileNotes;

/// <summary>
/// The descriptions of files, one per file for the whole space (agents/docs/features/descriptions.md).
/// </summary>
public static class FileNoteEndpoints
{
    private const string GetDescription = """
        A file has one description, in Markdown, which everyone who sees the file can read. `text` is null when the
        file has none; `author` is null for visitors without an account. Listings and searches give `described: true` on each file that has one, and the search terms
        `desc:word`, `desc:"some words"`, `desc:yes` and `desc:no` find them. `GET files/properties` and
        `GET files/details` give it as `note`. Files of the library only, not of connections.
        """;

    private static readonly string SetDescription = $"""
        Writes the description of a file, at most {FileNote.MaxTextLength} characters, and keeps who wrote it and when.
        A `text` that holds only spaces takes the description away. A file not indexed yet is indexed (its folder only)
        first. The description follows the file when it is renamed or moved, waits with it in the trash and while it is
        missing, and goes when the file is deleted for good.
        """;

    /// <summary>Maps the routes of descriptions (<c>/file-notes</c>).</summary>
    public static RouteGroupBuilder MapFileNoteEndpoints(this RouteGroupBuilder api)
    {
        var notes = api.MapGroup("/file-notes").WithTags("Descriptions");

        notes
            .MapGet("/", GetAsync)
            .RequireRight(Rights.Browse)
            .FolderScoped("files.browse at the file")
            .WithName("GetFileNote")
            .WithSummary("The description of a file.")
            .WithDescription(GetDescription);

        notes
            .MapPut("/", SetAsync)
            .RequireRight(Rights.DescribeFiles)
            .FolderScoped("files.describe at the file")
            .WithName("SetFileNote")
            .WithSummary("Writes, changes or takes away the description of a file.")
            .WithDescription(SetDescription);

        return api;
    }

    private static async Task<Results<Ok<FileNoteView>, NotFound>> GetAsync(
        FileNoteService service,
        FileNoteViews views,
        CurrentAccess current,
        LibraryPaths paths,
        string? path,
        CancellationToken cancellationToken
    )
    {
        var state = await current.GetAsync();
        if (path is null || !MarkRoutes.IsFileAllowed(state, paths, path, Rights.Browse))
            return TypedResults.NotFound();
        paths.TryResolve(path, out var fullPath);
        var note = await service.GetAsync(fullPath, cancellationToken);
        var view = await views.ViewAsync(paths.ToRelative(fullPath)!, note, state.User is not null, cancellationToken);
        return TypedResults.Ok(view);
    }

    private static async Task<Results<Ok<FileNoteView>, NotFound, ValidationProblem>> SetAsync(
        FileNoteService service,
        FileNoteViews views,
        CurrentAccess current,
        LibraryPaths paths,
        FileNoteInput input,
        CancellationToken cancellationToken
    )
    {
        var state = await current.GetAsync();
        if (input.Path is not { } path || !MarkRoutes.IsFileAllowed(state, paths, path, Rights.DescribeFiles))
            return TypedResults.NotFound();
        if (input.Text is null)
            return TextMissing();

        var result = await service.SetAsync(path, input.Text, state.User?.Id, cancellationToken);
        if (result.FullPath is not { } fullPath)
            return MarkRoutes.Refused(result.Errors);
        return TypedResults.Ok(
            await views.ViewAsync(paths.ToRelative(fullPath)!, result.Note, true, cancellationToken)
        );
    }

    private static ValidationProblem TextMissing() =>
        TypedResults.ValidationProblem(
            new Dictionary<string, string[]>
            {
                ["text"] = ["Give the text of the description. An empty text takes the description away."],
            }
        );
}
