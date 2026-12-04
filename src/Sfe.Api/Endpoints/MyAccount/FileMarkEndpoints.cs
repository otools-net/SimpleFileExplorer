using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Marking;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.MyAccount;

/// <summary>The signed-in account's favourites and ratings (agents/docs/features/favourites-and-ratings.md).</summary>
public static class FileMarkEndpoints
{
    private const string MarkDescription = """
        Each account has its own favourites and ratings. Listings and searches then give `favourite` and `rating`
        on each file, and the search terms `fav:yes`, `rating:4`, `rating:>=4` and `rating:none` find them.
        Files of the library only, not of connections. A file not indexed yet is indexed (its folder only) first.
        """;

    private static readonly string MarkManyDescription = $"""
        The same change on up to {FileMarkService.MaxFilesPerChange} files; a file the account may not mark
        fails the whole change, as a file that isn't there does.
        """;

    /// <summary>Maps the routes of the account's marks (<c>/me/marks</c>).</summary>
    public static RouteGroupBuilder MapFileMarkEndpoints(this RouteGroupBuilder api)
    {
        var marks = api.MapGroup("/me/marks").WithTags("Favourites and ratings").RequireRight(Rights.Marks);

        marks
            .MapPut("/", MarkAsync)
            .FolderScoped("account.marks at the file")
            .WithName("MarkFile")
            .WithSummary("Adds a file to the account's favourites or takes it out, or rates it.")
            .WithDescription(MarkDescription);

        marks
            .MapPut("/batch", MarkManyAsync)
            .FolderScoped("account.marks at every file, else nothing changes")
            .WithName("MarkFiles")
            .WithSummary("Adds files to the account's favourites or takes them out, or rates them.")
            .WithDescription(MarkManyDescription);

        return api;
    }

    private static async Task<Results<Ok<FileMarkView>, NotFound, ValidationProblem, ForbidHttpResult>> MarkAsync(
        FileMarkService service,
        CurrentAccess current,
        LibraryPaths paths,
        FileMarkInput input,
        CancellationToken cancellationToken
    )
    {
        if (await current.GetAsync() is not { User: { } user } state)
            return TypedResults.Forbid();
        if (input.Path is not { } path || !IsMarkableFile(state, paths, path))
            return TypedResults.NotFound();

        var change = new FileMarkChange([path], input.Favourite, input.Rating);
        var result = await service.SetAsync(user.Id, change, cancellationToken);
        if (result.Files is not [var file])
            return Refused(result);
        return TypedResults.Ok(file);
    }

    private static async Task<
        Results<Ok<IReadOnlyList<FileMarkView>>, ValidationProblem, ForbidHttpResult>
    > MarkManyAsync(
        FileMarkService service,
        CurrentAccess current,
        LibraryPaths paths,
        FileMarksInput input,
        CancellationToken cancellationToken
    )
    {
        if (await current.GetAsync() is not { User: { } user } state)
            return TypedResults.Forbid();
        var requested = input.Paths ?? [];
        if (!state.AllowsAll(paths, requested, Rights.Marks))
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["paths"] = ["Some of these files are not files of the library."] }
            );
        }

        var change = new FileMarkChange(requested, input.Favourite, input.Rating);
        var result = await service.SetAsync(user.Id, change, cancellationToken);
        if (result.Files is not { } files)
            return Refused(result);
        return TypedResults.Ok(files);
    }

    /// <summary>The path is a file of the library where the subject may mark files.</summary>
    private static bool IsMarkableFile(AccessState state, LibraryPaths paths, string path) =>
        state.Check(paths, path, Rights.Marks) == PathVerdict.Allowed
        && paths.TryResolve(path, out var fullPath)
        && File.Exists(fullPath);

    private static ValidationProblem Refused(FileMarkResult result) =>
        TypedResults.ValidationProblem(result.Errors ?? new Dictionary<string, string[]>());
}
