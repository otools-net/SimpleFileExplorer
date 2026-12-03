using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Endpoints.FileManagement;
using Otools.Net.Sfe.Api.Security.JobChecks;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Files.Compression.Catalogs;
using Otools.Net.Sfe.Core.Files.Jobs;

namespace Otools.Net.Sfe.Api.Endpoints.ArchiveFiles;

/// <summary>
/// An archive extracted into the library: the route starting the job (see <see cref="ExploreEndpoints"/>).
/// </summary>
public static partial class ExploreEndpoints
{
    private static async Task<
        Results<Accepted<FileJobView>, NotFound, ForbidHttpResult, ValidationProblem, ProblemHttpResult>
    > Extract(
        FileJobs jobs,
        AccessService accounts,
        RightsEvaluator rights,
        [AsParameters] ExploreServices services,
        ExtractRequest request
    )
    {
        var (_, _, paths, serverFiles, work, unlocks, _, _, current, context) = services;
        var state = await current.GetAsync();
        if (state.Tenant is not { } tenant || !state.Has(Rights.ExtractFiles))
            return TypedResults.Forbid();
        if (InvalidExtraction(request) is { } invalid)
            return invalid;

        var (full, canonical, refused) = await ResolveAsync(
            services,
            request.Archive,
            Rights.ViewFiles,
            Rights.Download
        );
        if (refused is { } forbidden)
            return forbidden ? TypedResults.Forbid() : TypedResults.NotFound();

        var password = unlocks.PasswordFor(request.Unlock, tenant.Id, ArchiveUnlocks.OwnerOf(context), full)
            ?? (string.IsNullOrEmpty(request.Password) ? null : request.Password);
        var chosen = ChooseEntries(services, request, full, canonical, password);
        if (chosen.Refused is { } refusal)
            return refusal is ProblemHttpResult problem ? problem : TypedResults.NotFound();

        var jobToken = current.JobToken();
        var access = new FileJobAccess(accounts, rights, paths, serverFiles, work, tenant, state.User?.Id, jobToken);
        // InvalidExtraction refused a request without a target.
        var view = jobs.Start(
            new FileJobRequest(
                FileJobKind.Extract,
                [canonical],
                request.Target!,
                request.Conflicts,
                Entries: chosen.Paths,
                NewFolder: request.NewFolder
            ),
            FileEndpoints.Actor(state),
            access,
            password
        );
        return TypedResults.Accepted(ApiRoutes.Link($"files/jobs/{view.Id}"), view);
    }

    /// <summary>
    /// The paths in the archive of the entries an extraction chose (null: all of it), or why they can't be had
    /// (<paramref name="Refused"/>: 404, a problem).
    /// </summary>
    private sealed record ChosenEntries(IReadOnlyList<string>? Paths, IResult? Refused = null);

    private static int ChosenCount(ExtractRequest request)
    {
        return (request.Folders?.Count ?? 0) + (request.Files?.Count ?? 0);
    }

    /// <summary>Why an extraction is refused before its archive is looked at (400); null when it isn't.</summary>
    private static ValidationProblem? InvalidExtraction(ExtractRequest request)
    {
        // "" is the library's root.
        if (request.Target is null)
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["target"] = ["Name the folder to extract into."] }
            );
        }

        if (ChosenCount(request) <= MaxExtractChosen)
            return null;
        return TypedResults.ValidationProblem(
            new Dictionary<string, string[]>
            {
                ["folders"] = [$"Choose at most {MaxExtractChosen} folders and files, or the folder holding them."],
            }
        );
    }

    /// <summary>
    /// The entries <paramref name="request"/> chose, from the archive's catalog (read already: it is not started
    /// here); all of it when none are chosen.
    /// </summary>
    private static ChosenEntries ChooseEntries(
        ExploreServices services,
        ExtractRequest request,
        string full,
        string canonical,
        string? password
    )
    {
        if (ChosenCount(request) == 0)
            return new(null);
        // Ids are those of the listing the person saw: its catalog says which paths they are.
        if (FormatOf(full, services.Options.CurrentValue) is not { } format)
            return new(null, NotExplorable());
        var state = CatalogOf(
            services.Catalogs,
            new(full, canonical, format),
            request.Unlock,
            password,
            services.Limits.For(services.Context)
        );
        if (UnreadyCatalog(state) is { } problem)
            return new(null, problem);
        return PathsOf(state.Catalog!, request);
    }

    /// <summary>Why a catalog can't name the entries chosen (being read, too many reads, unreadable, locked).</summary>
    private static ProblemHttpResult? UnreadyCatalog(ArchiveCatalogState state)
    {
        if (state.Status == ArchiveCatalogStatus.Building)
        {
            return TypedResults.Problem(
                "The archive's list is still being read: try again in a moment.",
                statusCode: StatusCodes.Status409Conflict,
                type: ReadingType
            );
        }

        if (state.Status == ArchiveCatalogStatus.Limited)
            return TooManyReads();
        if (state.Catalog is not { } catalog)
            return Unreadable(state.Error);
        if (!catalog.Summary().NeedsPassword)
            return null;
        return TypedResults.Problem(
            "The archive's list is protected by a password: unlock it first.",
            statusCode: StatusCodes.Status403Forbidden,
            type: WrongPasswordType
        );
    }

    /// <summary>
    /// The paths of the folders and files chosen by id (404 for an id the catalog doesn't have); the root chosen
    /// is all of it.
    /// </summary>
    private static ChosenEntries PathsOf(ArchiveCatalog catalog, ExtractRequest request)
    {
        var folderPaths = new Dictionary<long, string?>();
        string? FolderPath(long id) =>
            folderPaths.TryGetValue(id, out var known) ? known : folderPaths[id] = catalog.PathOf(id);
        var list = new List<string>();
        foreach (var id in request.Folders ?? [])
        {
            if (FolderPath(id) is not { } folder)
                return new(null, TypedResults.NotFound());
            // The root: all of it.
            if (folder.Length == 0)
                return new(null);
            list.Add(folder);
        }
        foreach (var id in request.Files ?? [])
        {
            if (catalog.Entry(id) is not { } file || FolderPath(file.FolderId) is not { } folder)
                return new(null, TypedResults.NotFound());
            list.Add(folder.Length == 0 ? file.Name : $"{folder}/{file.Name}");
        }
        return new(list);
    }
}
