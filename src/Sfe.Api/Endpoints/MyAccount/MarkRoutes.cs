using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.MyAccount;

/// <summary>What the routes of favourites and ratings share: the files they take, and their refusals.</summary>
internal static class MarkRoutes
{
    /// <summary>The path is a file of the library where the subject has <paramref name="right"/>.</summary>
    public static bool IsFileAllowed(AccessState state, LibraryPaths paths, string path, string right) =>
        state.Check(paths, path, right) == PathVerdict.Allowed
        && paths.TryResolve(path, out var fullPath)
        && File.Exists(fullPath);

    public static ValidationProblem NotAllFiles() =>
        TypedResults.ValidationProblem(
            new Dictionary<string, string[]> { ["paths"] = ["Some of these files are not files of the library."] }
        );

    public static ValidationProblem FavouriteMissing() =>
        TypedResults.ValidationProblem(
            new Dictionary<string, string[]>
            {
                ["favourite"] = ["Say whether the files should be favourites: true adds them, false takes them out."],
            }
        );

    public static ValidationProblem RatingMissing() =>
        TypedResults.ValidationProblem(
            new Dictionary<string, string[]>
            {
                ["rating"] = ["Give a rating from 1 to 5 stars, or 0 to take the rating away."],
            }
        );

    public static ValidationProblem Refused(IReadOnlyDictionary<string, string[]>? errors) =>
        TypedResults.ValidationProblem(errors ?? new Dictionary<string, string[]>());
}
