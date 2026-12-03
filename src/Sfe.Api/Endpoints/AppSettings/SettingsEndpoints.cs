using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Endpoints.ConnectionSetup;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Settings;
using Otools.Net.Sfe.Core.Settings.Levels;
using Otools.Net.Sfe.Core.Settings.Models;

namespace Otools.Net.Sfe.Api.Endpoints.AppSettings;

/// <summary>
/// The settings by level (<c>api/settings</c>) and each account's preferences (<c>api/me/preferences</c>).
/// </summary>
public static class SettingsEndpoints
{
    /// <summary>Every right that changes some setting: the routes need one of them, each setting its own.</summary>
    private static readonly string[] AnySettingsRight =
    [
        Rights.ServerSettings,
        .. RightCatalog.All.Where(r => r.Id.StartsWith("settings.", StringComparison.Ordinal)).Select(r => r.Id),
    ];

    /// <summary>Maps the settings routes.</summary>
    public static RouteGroupBuilder MapSettingsEndpoints(this RouteGroupBuilder api)
    {
        MapSettings(api);
        MapPreferences(api);
        return api;
    }

    private const string LevelDescription = """
        `level` is `server` (the server settings page, over the configuration files: server administrators) or
        `tenant` (the library's settings, over the server's). Without it: `server` for server administrators,
        `tenant` otherwise. The library root, the database, ffmpeg and the system commands are only set in the
        configuration files.
        """;

    /// <summary>The routes under <c>/settings</c>.</summary>
    private static void MapSettings(RouteGroupBuilder api)
    {
        var settings = api.MapGroup("/settings").WithTags("Settings").RequireRight(AnySettingsRight);

        settings
            .MapGet("/", GetAsync)
            .WithName("GetSettings")
            .WithSummary(
                "Settings of a level, with the values in effect and, for each, where it comes from and whether it can "
                    + "be changed."
            )
            .WithDescription(LevelDescription);

        settings
            .MapPut("/", SaveAsync)
            .WithName("SaveSettings")
            .WithSummary("Saves the settings of a level; they apply right away.")
            .WithDescription(
                LevelDescription
                    + """

                    Only the settings the level may change are kept, when they differ from what it inherits. Changing
                    one it may not change (locked above, outside its scope, or without the section's right) is a
                    validation error.
                    """
            );

        MapSettingChanges(settings);
    }

    /// <summary>Changes, locks and resets of the settings of a level.</summary>
    private static void MapSettingChanges(RouteGroupBuilder settings)
    {
        settings
            .MapPatch("/", SaveChangesAsync)
            .WithName("SaveSettingChanges")
            .WithSummary(
                "Saves only the settings sent (and lock changes) at a level; the others keep what the level has."
            )
            .WithDescription(
                LevelDescription
                    + """

                    `values` maps setting keys (`player.seekSeconds`) to their new value; one equal to what the level
                    inherits follows the levels above again. `lock` / `unlock` list the settings this level starts or
                    stops locking for the levels below. The values are checked with those in effect; nothing is saved
                    when one is refused.
                    """
            );

        settings
            .MapPut("/locks", SaveLocksAsync)
            .WithName("SaveSettingLocks")
            .WithSummary("Locks settings at a level: the levels below (libraries, users) cannot change them.")
            .WithDescription(LevelDescription);

        settings
            .MapDelete("/", ResetAsync)
            .WithName("ResetSettings")
            .WithSummary("Forgets a level's values: the levels above apply again.")
            .WithDescription(LevelDescription);
    }

    /// <summary>The routes under <c>/me/preferences</c>.</summary>
    private static void MapPreferences(RouteGroupBuilder api)
    {
        var preferences = api.MapGroup("/me/preferences").WithTags("Settings").RequireRight(Rights.OwnPreferences);

        preferences
            .MapGet("/", GetPreferencesAsync)
            .WithName("GetPreferences")
            .WithSummary(
                "The signed-in user's own preferences (theme, page sizes, player...) over the library's settings."
            );

        preferences
            .MapPut("/", SavePreferencesAsync)
            .WithName("SavePreferences")
            .WithSummary(
                "Saves the signed-in user's own preferences; settings locked by the library or the server cannot "
                    + "change."
            );

        preferences
            .MapPatch("/", SavePreferenceChangesAsync)
            .WithName("SavePreferenceChanges")
            .WithSummary("Saves only the preferences sent (`values` by setting key); the others stay as they are.");

        preferences
            .MapDelete("/", ResetPreferencesAsync)
            .WithName("ResetPreferences")
            .WithSummary("Forgets the signed-in user's preferences: the library's settings apply again.");
    }

    /// <summary>
    /// The level asked for and who may change what there; null when the caller may not use that level.
    /// </summary>
    private static (SettingLevel Level, Func<SettingDefinition, bool>? CanChange)? Resolve(
        AccessState state,
        string? level
    )
    {
        var server = state.Has(Rights.ServerSettings);
        var chosen = level?.ToLowerInvariant() switch
        {
            null or "" => server ? SettingLevel.Server : SettingLevel.Tenant,
            "server" => SettingLevel.Server,
            "tenant" or "library" => SettingLevel.Tenant,
            _ => (SettingLevel?)null,
        };
        if (chosen is null || chosen == SettingLevel.Server && !server)
            return null;
        return chosen == SettingLevel.Server
            ? (SettingLevel.Server, null)
            : (SettingLevel.Tenant, definition => state.Has(definition.Right));
    }

    private static async Task<Results<Ok<SettingsView>, ForbidHttpResult>> GetAsync(
        SettingsService service,
        CurrentAccess current,
        CancellationToken cancellationToken,
        string? level = null
    )
    {
        var state = await current.GetAsync();
        if (Resolve(state, level) is not var (chosen, canChange))
            return TypedResults.Forbid();
        return TypedResults.Ok(await service.GetAsync(chosen, state.Tenant?.Id, null, canChange, cancellationToken));
    }

    private static async Task<Results<Ok<SettingsView>, ValidationProblem, ForbidHttpResult>> SaveAsync(
        [AsParameters] SettingsServices services,
        EditableSettings values,
        CancellationToken cancellationToken,
        string? level = null
    )
    {
        var (service, current, providers) = services;
        var state = await current.GetAsync();
        if (Resolve(state, level) is not var (chosen, canChange))
            return TypedResults.Forbid();
        if (ConnectionKindChecks.Errors(providers, values.Connections?.Providers, service) is { } unknown)
            return TypedResults.ValidationProblem(unknown);
        var (view, errors) = await service.SaveAsync(
            chosen,
            state.Tenant?.Id,
            null,
            values,
            canChange,
            cancellationToken
        );
        return view is null ? TypedResults.ValidationProblem(errors!) : TypedResults.Ok(view);
    }

    private static async Task<Results<Ok<SettingsView>, ValidationProblem, ForbidHttpResult>> SaveChangesAsync(
        [AsParameters] SettingsServices services,
        SettingChanges changes,
        CancellationToken cancellationToken,
        string? level = null
    )
    {
        var (service, current, providers) = services;
        var state = await current.GetAsync();
        if (Resolve(state, level) is not var (chosen, canChange))
            return TypedResults.Forbid();
        if (ConnectionKindChecks.Errors(providers, changes, service) is { } unknown)
            return TypedResults.ValidationProblem(unknown);
        var (view, errors) = await service.SaveChangesAsync(
            chosen,
            state.Tenant?.Id,
            null,
            changes,
            canChange,
            cancellationToken
        );
        return view is null ? TypedResults.ValidationProblem(errors!) : TypedResults.Ok(view);
    }

    private static async Task<Results<Ok<SettingsView>, ValidationProblem>> SavePreferenceChangesAsync(
        SettingsService service,
        CurrentAccess current,
        SettingChanges changes,
        CancellationToken cancellationToken
    )
    {
        var state = await current.GetAsync();
        var (view, errors) = await service.SaveChangesAsync(
            SettingLevel.User,
            state.Tenant?.Id,
            state.User!.Id,
            changes,
            null,
            cancellationToken
        );
        return view is null ? TypedResults.ValidationProblem(errors!) : TypedResults.Ok(view);
    }

    private static async Task<Results<Ok<SettingsView>, ValidationProblem, ForbidHttpResult>> SaveLocksAsync(
        SettingsService service,
        CurrentAccess current,
        SettingLocks locks,
        CancellationToken cancellationToken,
        string? level = null
    )
    {
        var state = await current.GetAsync();
        if (Resolve(state, level) is not var (chosen, canChange))
            return TypedResults.Forbid();
        var (view, errors) = await service.SaveLocksAsync(
            chosen,
            state.Tenant?.Id,
            locks.Keys ?? [],
            canChange,
            cancellationToken
        );
        return view is null ? TypedResults.ValidationProblem(errors!) : TypedResults.Ok(view);
    }

    private static async Task<Results<Ok<SettingsView>, ForbidHttpResult>> ResetAsync(
        SettingsService service,
        CurrentAccess current,
        CancellationToken cancellationToken,
        string? level = null
    )
    {
        var state = await current.GetAsync();
        if (Resolve(state, level) is not var (chosen, canChange))
            return TypedResults.Forbid();
        return TypedResults.Ok(await service.ResetAsync(chosen, state.Tenant?.Id, null, canChange, cancellationToken));
    }

    private static async Task<Ok<SettingsView>> GetPreferencesAsync(
        SettingsService service,
        CurrentAccess current,
        CancellationToken cancellationToken
    )
    {
        var state = await current.GetAsync();
        return TypedResults.Ok(
            await service.GetAsync(SettingLevel.User, state.Tenant?.Id, state.User!.Id, null, cancellationToken)
        );
    }

    private static async Task<Results<Ok<SettingsView>, ValidationProblem>> SavePreferencesAsync(
        SettingsService service,
        CurrentAccess current,
        EditableSettings values,
        CancellationToken cancellationToken
    )
    {
        var state = await current.GetAsync();
        var (view, errors) = await service.SaveAsync(
            SettingLevel.User,
            state.Tenant?.Id,
            state.User!.Id,
            values,
            null,
            cancellationToken
        );
        return view is null ? TypedResults.ValidationProblem(errors!) : TypedResults.Ok(view);
    }

    private static async Task<Ok<SettingsView>> ResetPreferencesAsync(
        SettingsService service,
        CurrentAccess current,
        CancellationToken cancellationToken
    )
    {
        var state = await current.GetAsync();
        return TypedResults.Ok(
            await service.ResetAsync(SettingLevel.User, state.Tenant?.Id, state.User!.Id, null, cancellationToken)
        );
    }
}
