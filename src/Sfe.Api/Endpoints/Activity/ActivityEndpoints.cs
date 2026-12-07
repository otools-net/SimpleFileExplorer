using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Activity;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.Activity;

/// <summary>The space's activity, as each reader may see it (agents/docs/features/activity.md).</summary>
public static class ActivityEndpoints
{
    /// <summary>The lines a page holds when the request names no <c>limit</c>.</summary>
    public const int DefaultLimit = 50;

    private static readonly string ListDescription = $"""
        What was added (uploaded, made, extracted, written over the network drive, or found by a scan), moved, copied,
        renamed, deleted, put back from the trash and tagged in the space, newest first. Events of the same kind by
        the same person in the same folder are grouped into one line while they come within ten minutes of each other,
        with a `count` and the first few `names`. Only lines of folders the caller can see are given, checked when
        read; `path` keeps those of a folder and the folders below it, `kinds` (comma-separated, such as
        `added,copied`) those of some kinds. Pages of at most {ActivityStore.MaxPageSize} lines (`limit`,
        {DefaultLimit} by default); pass `next` as `before` for the next. A page may hold fewer lines than asked
        while `next` is not null: lines the caller can't see were skipped. Kept 90 days by default
        (`files.activity.retentionDays`) and {ActivityStore.MaxEntries:N0} lines at most per space; nothing is kept
        while `files.activity.enabled` is off.
        """;

    /// <summary>Maps the route of the activity (<c>/activity</c>).</summary>
    public static RouteGroupBuilder MapActivityEndpoints(this RouteGroupBuilder api)
    {
        api.MapGroup("/activity")
            .WithTags("Activity")
            .MapGet("/", ListAsync)
            .RequireRight(Rights.ViewActivity)
            .FolderScoped("library.browse at the folder of each line")
            .WithName("GetActivity")
            .WithSummary("What was done in the space, or in a folder and below it.")
            .WithDescription(ListDescription);
        return api;
    }

    private static async Task<Results<Ok<ActivityList>, NotFound>> ListAsync(
        [AsParameters] ActivityServices services,
        [AsParameters] ActivityAsked asked,
        CancellationToken cancellationToken
    )
    {
        var (store, accounts, current, paths) = services;
        var state = await current.GetAsync();
        string? folder = null;
        var relative = LibraryPaths.NormalizeRelative(asked.Path);
        if (relative is null)
            return TypedResults.NotFound();
        if (relative.Length > 0)
        {
            if (state.At(paths, relative) is not { IsVisible: true } || !paths.TryResolve(relative, out folder))
                return TypedResults.NotFound();
        }

        var views = new ActivityViews(state, paths);
        var limit = asked.Limit ?? DefaultLimit;
        var query = new ActivityQuery(folder, KindsOf(asked.Kinds), ActivityCursor.Parse(asked.Before), limit);
        var page = await store.PageAsync(query, views.View, cancellationToken);
        var names = await NamesAsync(accounts, page.Items, cancellationToken);
        var items = page
            .Items.Select(seen =>
                seen.AccountId is { } id ? seen.Line with { Name = names.GetValueOrDefault(id) } : seen.Line
            )
            .ToList();
        return TypedResults.Ok(new ActivityList(items, page.Next));
    }

    /// <summary>The kinds named (unknown words left out); null for every kind.</summary>
    private static List<ActivityKind>? KindsOf(string? kinds)
    {
        var list = (kinds ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(word =>
                Enum.TryParse<ActivityKind>(word, ignoreCase: true, out var kind) ? kind : (ActivityKind?)null
            )
            .OfType<ActivityKind>()
            .Where(Enum.IsDefined)
            .ToList();
        return list.Count == 0 ? null : list;
    }

    /// <summary>The names the accounts of <paramref name="lines"/> have today, read once.</summary>
    private static async Task<IReadOnlyDictionary<int, string>> NamesAsync(
        AccessService accounts,
        IReadOnlyList<SeenLine> lines,
        CancellationToken cancellationToken
    )
    {
        var ids = lines.Select(l => l.AccountId).OfType<int>().Distinct().ToList();
        return ids.Count == 0 ? new Dictionary<int, string>() : await accounts.ShownNamesAsync(ids, cancellationToken);
    }
}
