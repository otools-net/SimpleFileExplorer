using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Api.Tenancy;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Options.Accounts;
using Otools.Net.Sfe.Core.Paths;
using TenantCreated = Microsoft.AspNetCore.Http.HttpResults.Results<
    Microsoft.AspNetCore.Http.HttpResults.Created<Otools.Net.Sfe.Api.Endpoints.Administration.TenantDetails>,
    Microsoft.AspNetCore.Http.HttpResults.NoContent,
    Microsoft.AspNetCore.Http.HttpResults.ValidationProblem,
    Microsoft.AspNetCore.Http.HttpResults.ProblemHttpResult
>;

namespace Otools.Net.Sfe.Api.Endpoints.Administration;

/// <summary>The libraries of the server (<c>api/tenants</c>), managed by its administrators.</summary>
public static class TenantEndpoints
{
    private const string CreateTenantDescription = """
        The index of its library goes to `Sfe:Tenants:ConnectionString` (with `{tenant}` for its short name),
        else next to the first space's (SQLite: `tenants/{slug}.db` beside its file; SQL Server: database
        `{database}_{slug}` on the same server, which the server's account must be allowed to create). Its
        caches go under `{CacheDirectory}/tenants/{slug}`. With `validateOnly=true`, only the checks run (folder,
        name, short name, rights): 204 when the space would be created, nothing made (a wizard's steps ask so).
        """;

    /// <summary>Maps the tenant routes (<c>/tenants</c>…).</summary>
    public static RouteGroupBuilder MapTenantEndpoints(this RouteGroupBuilder api)
    {
        var tenants = api.MapGroup("/tenants").WithTags("Spaces").RequireRight(Rights.ManageTenants);

        tenants
            .MapGet("/", ListAsync)
            .WithName("GetTenants")
            .WithSummary("Every space (tenant), with its library folder and its numbers of accounts and groups.");

        tenants
            .MapGet("/folders", Folders)
            .NotLibraryPaths()
            .WithName("GetTenantFolders")
            .WithSummary(
                "Folders a space's library folder can be chosen in (the configured root, or "
                    + "`Sfe:Tenants:AllowedRoots` while `Sfe:Tenants:UseAllowedRoots` is on)."
            )
            .WithDescription("Without `path`, the allowed roots; with one, its sub-folders (hidden ones left out).");

        tenants
            .MapPost("/", CreateAsync)
            .WithName("CreateTenant")
            .WithSummary(
                "Creates a space on a folder inside the allowed roots, with its own index, tags, settings and groups."
            )
            .WithDescription(CreateTenantDescription);

        tenants
            .MapPut("/{id:int}", UpdateAsync)
            .WithName("UpdateTenant")
            .WithSummary(
                "Renames a space, opens or closes it to guests, disables it, and sets the rights nobody gets there."
            );

        tenants
            .MapDelete("/{id:int}", DeleteAsync)
            .WithName("DeleteTenant")
            .WithSummary("Deletes a space's groups and settings; its index database and caches stay on the disk.");

        return api;
    }

    private static async Task<Ok<List<TenantDetails>>> ListAsync(
        AccessService accounts,
        IConfiguration configuration,
        CancellationToken cancellationToken
    )
    {
        var details = new List<TenantDetails>();
        foreach (var tenant in await accounts.GetTenantsAsync(cancellationToken))
            details.Add(await DetailsAsync(accounts, configuration, tenant, cancellationToken));
        return TypedResults.Ok(details);
    }

    private static Results<Ok<FolderPicker>, NotFound> Folders(IConfiguration configuration, string? path = null)
    {
        var roots = AllowedRoots(configuration);
        if (string.IsNullOrWhiteSpace(path))
        {
            return TypedResults.Ok(
                new FolderPicker(null, null, roots.Where(Directory.Exists).Select(r => new FolderChoice(r, r)).ToList())
            );
        }

        var folder = Full(path);
        if (folder is null || !roots.Any(root => IsInside(root, folder)) || !Directory.Exists(folder))
            return TypedResults.NotFound();

        var parent = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(folder));
        var folders = new DirectoryInfo(folder)
            .EnumerateDirectories()
            .Where(d => !d.Attributes.HasFlag(FileAttributes.Hidden) && !d.Name.StartsWith('.'))
            .OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(d => new FolderChoice(d.Name, d.FullName))
            .ToList();
        return TypedResults.Ok(
            new FolderPicker(
                folder,
                parent is not null && roots.Any(root => IsInside(root, parent)) ? parent : null,
                folders
            )
        );
    }

    private static async Task<TenantCreated> CreateAsync(
        [AsParameters] TenantServices services,
        TenantInput input,
        CancellationToken cancellationToken,
        bool validateOnly = false
    )
    {
        var (accounts, _, configuration, _) = services;
        var root = Full(input.Root);
        if (RootError(configuration, root) is { } rootError)
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["root"] = [rootError] });
        if (validateOnly)
        {
            return await accounts.CheckNewTenantAsync(input, cancellationToken) is { } refused
                ? TypedResults.ValidationProblem(refused.Errors!)
                : TypedResults.NoContent();
        }

        var result = await accounts.CreateTenantAsync(input, root!, cancellationToken);
        if (result.Status != AccessStatus.Ok)
        {
            return result.Status == AccessStatus.Invalid
                ? TypedResults.ValidationProblem(result.Errors!)
                : TypedResults.Problem(result.Problem, statusCode: StatusCodes.Status409Conflict);
        }

        // Its index database is created now, so that a wrong connection string shows at once.
        if (!await TryCreateIndexAsync(services, result.Value!, cancellationToken))
        {
            return TypedResults.Problem(
                "The index of the space's library cannot be created: the reason is in the server's log (Administration "
                    + "› Logs).",
                statusCode: StatusCodes.Status409Conflict
            );
        }

        var details = await DetailsAsync(accounts, configuration, result.Value!, cancellationToken);
        return TypedResults.Created(ApiRoutes.Location($"tenants/{details.Id}"), details);
    }

    /// <summary>
    /// The new space's index database created; when it can't be, the space is deleted again and the reason logged
    /// (it names database servers and files: in the log, which its administrators read).
    /// </summary>
    private static async Task<bool> TryCreateIndexAsync(
        TenantServices services,
        TenantInfo tenant,
        CancellationToken cancellationToken
    )
    {
        var (accounts, registry, _, loggers) = services;
        try
        {
            await registry.GetAsync(tenant.Id, cancellationToken);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await accounts.DeleteTenantAsync(tenant.Id, cancellationToken);
            loggers
                .CreateLogger(typeof(TenantEndpoints))
                .LogError(ex, "The index of the new space {Space} cannot be created", tenant.Slug);
            return false;
        }
    }

    private static async Task<Results<Ok<TenantDetails>, ValidationProblem, NotFound, ProblemHttpResult>> UpdateAsync(
        [AsParameters] TenantServices services,
        int id,
        TenantInput input,
        CancellationToken cancellationToken
    )
    {
        var (accounts, registry, configuration, _) = services;
        var result = await accounts.UpdateTenantAsync(id, input, cancellationToken);
        switch (result.Status)
        {
            case AccessStatus.NotFound:
                return TypedResults.NotFound();
            case AccessStatus.Invalid:
                return TypedResults.ValidationProblem(result.Errors!);
            case AccessStatus.Conflict:
                return TypedResults.Problem(result.Problem, statusCode: StatusCodes.Status409Conflict);
        }

        if (result.Value!.Disabled)
            await registry.StopAsync(id);
        return TypedResults.Ok(await DetailsAsync(accounts, configuration, result.Value, cancellationToken));
    }

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> DeleteAsync(
        AccessService accounts,
        TenantRegistry registry,
        int id,
        CancellationToken cancellationToken
    )
    {
        var result = await accounts.DeleteTenantAsync(id, cancellationToken);
        if (result.Status == AccessStatus.NotFound)
            return TypedResults.NotFound();
        if (result.Status != AccessStatus.Ok)
            return TypedResults.Problem(result.Problem, statusCode: StatusCodes.Status409Conflict);

        await registry.StopAsync(id);
        return TypedResults.NoContent();
    }

    private static async Task<TenantDetails> DetailsAsync(
        AccessService accounts,
        IConfiguration configuration,
        TenantInfo tenant,
        CancellationToken cancellationToken
    ) =>
        new(
            tenant.Id,
            tenant.Slug,
            tenant.Name,
            tenant.GuestAccess,
            tenant.IsDefault,
            tenant.Disabled,
            tenant.Root ?? ConfiguredRoot(configuration) ?? string.Empty,
            tenant.DisabledRights,
            (await accounts.GetUsersAsync(tenant.Id, cancellationToken)).Count,
            (await accounts.GetGroupsAsync(tenant.Id, cancellationToken)).Count
        );

    /// <summary>Why a space can't be made on <paramref name="root"/> (a full path); null when it can.</summary>
    private static string? RootError(IConfiguration configuration, string? root)
    {
        if (root is null || !Directory.Exists(root))
            return "Choose an existing folder of the server.";
        if (AllowedRoots(configuration).Any(allowed => IsInside(allowed, root)))
            return null;
        return Options(configuration).UsesAllowedRoots
            ? "This folder is outside the folders spaces may use (Sfe:Tenants:AllowedRoots)."
            : "This folder is outside the first space's library folder (Sfe:Root).";
    }

    /// <summary>
    /// <c>Sfe:Tenants:AllowedRoots</c> while <c>Sfe:Tenants:UseAllowedRoots</c> is on (or the list is set without
    /// it), else the configured root: full paths.
    /// </summary>
    private static List<string> AllowedRoots(IConfiguration configuration)
    {
        var options = Options(configuration);
        var allowed = options.UsesAllowedRoots ? options.AllowedRoots : [];
        return (allowed.Count > 0 ? allowed : [ConfiguredRoot(configuration) ?? string.Empty])
            .Select(Full)
            .OfType<string>()
            .Distinct(LibraryPaths.PathComparer)
            .ToList();
    }

    private static TenantOptions Options(IConfiguration configuration) =>
        configuration.GetSection($"{SfeOptions.SectionName}:{nameof(SfeOptions.Tenants)}").Get<TenantOptions>()
        ?? new TenantOptions();

    private static string? ConfiguredRoot(IConfiguration configuration) =>
        Full(configuration[$"{SfeOptions.SectionName}:{nameof(SfeOptions.Root)}"]);

    private static string? Full(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;
        try
        {
            var full = Path.GetFullPath(LibraryPaths.ExpandHome(path.Trim()));
            return Path.IsPathRooted(full) ? full : null;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    /// <summary>
    /// <paramref name="folder"/> is <paramref name="root"/> or below it (by the file system's rules for case), where
    /// both really are: a link inside an allowed root is no way to a folder outside it.
    /// </summary>
    private static bool IsInside(string root, string folder)
    {
        var relative = Path.GetRelativePath(LibraryPaths.RealPath(root), LibraryPaths.RealPath(folder));
        return relative == "."
            || !Path.IsPathRooted(relative)
                && relative != ".."
                && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }
}
