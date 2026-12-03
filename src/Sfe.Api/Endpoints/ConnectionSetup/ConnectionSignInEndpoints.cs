using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Endpoints.Sessions;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Api.Security.SignInSteps;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Settings;
using Otools.Net.Sfe.Core.Settings.Levels;

namespace Otools.Net.Sfe.Api.Endpoints.ConnectionSetup;

/// <summary>
/// Making a connection, or signing one in again, by signing in to the provider (<see cref="ConnectionSignInFlow"/>):
/// begin, then the provider's redirect back (<see cref="ConnectionProviderEndpoints.CallbackPath"/>) or the code
/// typed by the person. Who may: <see cref="ConnectionManagers.MayManage(AccessState, ConnectionDraft)"/>.
/// </summary>
public static class ConnectionSignInEndpoints
{
    /// <summary>Where the browser lands in the client after the redirect sign-in (under the app's address).</summary>
    public const string ClientPage = "/connections";

    /// <summary>
    /// Where it lands when the add-a-connection wizard began the sign-in (<see cref="SignInReturn.Wizard"/>).
    /// </summary>
    public const string WizardPage = "/wizard?id=add-connection&";

    /// <summary>Maps the connection sign in routes (<c>/connections</c>…).</summary>
    public static RouteGroupBuilder MapConnectionSignInEndpoints(this RouteGroupBuilder api)
    {
        var connections = api.MapGroup("/connections").WithTags("Connections");

        connections
            .MapPost("/authorize", Authorize)
            .RequireRight(ConnectionManagers.Rights)
            .AddEndpointFilter(ProviderSignInLimit.FilterAsync)
            .WithName("AuthorizeConnection")
            .WithSummary(
                "Begins making a connection: checks what is asked, then answers the provider's address to send the "
                    + "browser to (and the state it comes back with), or the connection when no more is needed."
            )
            .WithDescription(
                "`groups` (library and server levels, needs `connections.library`): the request's library's groups "
                    + "that use it once made, `read` or `write`, saved with it (a server-level one is then offered "
                    + "to that library). `return`: `wizard` brings the provider's redirect back to the "
                    + "add-a-connection wizard. `app` (needs `server.settings`): the settings of the kind's app "
                    + "by field id (`GET connections/providers`), for a kind not set up yet: checked as if saved, "
                    + "then saved as server settings when the sign-in begins (errors as `app.<id>`). With "
                    + "`validateOnly=true`, only "
                    + "the checks run (a wizard's step): a way to sign in needing no browser is tried at the "
                    + "provider; 204, nothing made nor saved."
            );

        connections
            .MapPost("/{id:int}/reauthorize", ReauthorizeAsync)
            .RequireRight(ConnectionManagers.Rights)
            .AddEndpointFilter(ProviderSignInLimit.FilterAsync)
            .WithName("ReauthorizeConnection")
            .WithSummary(
                "Begins signing a connection in again (its sign-in was refused or lost): the same connection, groups "
                    + "and rules afterwards. Its owner (account level) or who manages its level."
            );

        connections
            .MapPost("/authorize/complete", CompleteAsync)
            .RequireRight(ConnectionManagers.Rights)
            .AddEndpointFilter(ProviderSignInLimit.FilterAsync)
            .WithName("CompleteConnectionAuthorization")
            .WithSummary(
                "Ends a sign-in with what the person brings back (the code the provider shows). A state is used once, "
                    + "by the account that began it, within 10 minutes."
            );

        connections
            .MapGet(ConnectionProviderEndpoints.CallbackPath["/connections".Length..], CallbackAsync)
            .RequireRight(ConnectionManagers.Rights)
            .WithName("ConnectionOAuthCallback")
            .WithSummary(
                "Where the provider sends the browser back: ends the sign-in begun by this session's account and "
                    + "redirects into the web client (`connections?made=`, `?reconnected=` or `?error=`)."
            );

        return api;
    }

    private static async Task<
        Results<Ok<SignInBegun>, NoContent, ValidationProblem, ProblemHttpResult, ForbidHttpResult>
    > Authorize(
        ConnectRequest request,
        [AsParameters] SignInServices services,
        SettingsService settings,
        CancellationToken cancellationToken,
        bool validateOnly = false
    )
    {
        var (http, current, flow) = services;
        var state = await current.GetAsync();
        if (state.User is not { } user || state.Tenant is null)
            return TypedResults.Forbid();
        var draft = new ConnectionDraft(
            request.Kind,
            request.Name,
            request.Level,
            user.Id,
            state.TenantId,
            request.RootPath
        );
        var app = request.App is { Count: > 0 } typed ? typed : null;
        if (!ConnectionManagers.MayManage(state, draft) || !MayGiveGroups(state, request))
            return TypedResults.Forbid();
        if (app is not null && !state.Has(Rights.ServerSettings))
            return TypedResults.Forbid();
        if (app is not null && ProviderApps.Errors(request.Kind, app) is { Count: > 0 } wrong)
            return TypedResults.ValidationProblem(wrong);

        var context = new SignInContext(user.Id, state.TenantId, ConnectionProviderEndpoints.ReturnAddress(http));
        if (validateOnly || app is not null)
        {
            // With the app's settings, everything is checked before they are saved, then the sign-in begins.
            var check = await flow.CheckAsync(request, context, cancellationToken);
            if (validateOnly || check.Status != AccessStatus.Ok)
                return Answer(check);
            if (await SaveAppAsync(request.Kind, app!, state, settings, cancellationToken) is { } refused)
                return TypedResults.ValidationProblem(refused);
        }
        var begun = await flow.BeginAsync(request, context, cancellationToken);
        return begun.Status switch
        {
            AccessStatus.Ok => TypedResults.Ok(begun.Value!),
            AccessStatus.Invalid => TypedResults.ValidationProblem(begun.Errors!),
            _ => TypedResults.Problem(begun.Problem, statusCode: StatusCodes.Status409Conflict),
        };
    }

    private static async Task<
        Results<Ok<SignInBegun>, ValidationProblem, ProblemHttpResult, NotFound>
    > ReauthorizeAsync(
        int id,
        SignInAgain request,
        [AsParameters] SignInServices services,
        CancellationToken cancellationToken
    )
    {
        var (http, current, flow) = services;
        var state = await current.GetAsync();
        if (state.User is not { } user || state.Tenant is null)
            return TypedResults.NotFound();

        var context = new SignInContext(user.Id, state.TenantId, ConnectionProviderEndpoints.ReturnAddress(http));
        var begun = await flow.BeginReconnectAsync(
            id,
            request,
            context,
            draft => ConnectionManagers.MayManage(state, draft),
            cancellationToken
        );
        return begun.Status switch
        {
            AccessStatus.Ok => TypedResults.Ok(begun.Value!),
            AccessStatus.Invalid => TypedResults.ValidationProblem(begun.Errors!),
            AccessStatus.NotFound => TypedResults.NotFound(),
            _ => TypedResults.Problem(begun.Problem, statusCode: StatusCodes.Status409Conflict),
        };
    }

    private static async Task<Results<Ok<SignInDone>, ValidationProblem, ProblemHttpResult, NotFound>> CompleteAsync(
        SignInCompletionInput input,
        CurrentAccess current,
        ConnectionSignInFlow flow,
        CancellationToken cancellationToken
    )
    {
        var state = await current.GetAsync();
        if (state.User is not { } user)
            return TypedResults.NotFound();

        var done = await flow.CompleteAsync(
            input.State,
            user.Id,
            input.Fields ?? new Dictionary<string, string>(),
            draft => ConnectionManagers.MayManage(state, draft),
            cancellationToken
        );
        return done.Status switch
        {
            AccessStatus.Ok => TypedResults.Ok(done.Value!),
            AccessStatus.Invalid => TypedResults.ValidationProblem(done.Errors!),
            AccessStatus.NotFound => TypedResults.NotFound(),
            _ => TypedResults.Problem(done.Problem, statusCode: StatusCodes.Status409Conflict),
        };
    }

    /// <summary>
    /// The provider's redirect: <c>code</c> and <c>state</c>, or <c>error</c> when the person refused there. Changes
    /// state on a GET (the provider can only navigate): the state, bound to this session's account and used once, is
    /// the defence against a forged request.
    /// </summary>
    private static async Task<RedirectHttpResult> CallbackAsync(
        [AsParameters] OAuthCallback answer,
        CurrentAccess current,
        ConnectionSignInFlow flow,
        CancellationToken cancellationToken
    )
    {
        var (code, state, error, http) = answer;
        var access = await current.GetAsync();
        if (access.User is not { } user)
            return Back(http, SignInReturn.Connections, "error=signed-out");
        var page = flow.ReturnOf(state, user.Id);
        if (!string.IsNullOrEmpty(error) || string.IsNullOrEmpty(code))
        {
            flow.Abandon(state, user.Id);
            return Back(http, page, "error=refused");
        }

        var done = await flow.CompleteAsync(
            state,
            user.Id,
            new Dictionary<string, string> { ["code"] = code },
            draft => ConnectionManagers.MayManage(access, draft),
            cancellationToken
        );
        return done.Status switch
        {
            AccessStatus.Ok => Back(http, page, Landing(done.Value!)),
            AccessStatus.NotFound => Back(http, page, "error=expired"),
            _ => Back(http, page, "error=failed"),
        };
    }

    /// <summary>What the client's page is told of a sign-in ended.</summary>
    private static string Landing(SignInDone done) =>
        done switch
        {
            { Reconnected: true, OtherAccount: true } => $"reconnected={done.Connection.Id}&otherAccount=true",
            { Reconnected: true } => $"reconnected={done.Connection.Id}",
            _ => $"made={done.Connection.Id}",
        };

    /// <summary>
    /// Into the client, under the app's own address only (never an address from the request's query): the
    /// connections' landing page, or the wizard that began the sign-in.
    /// </summary>
    private static RedirectHttpResult Back(HttpRequest http, SignInReturn page, string query) =>
        TypedResults.Redirect(
            page == SignInReturn.Wizard ? $"{http.PathBase}{WizardPage}{query}" : $"{http.PathBase}{ClientPage}?{query}"
        );

    /// <summary>Giving groups a connection at once is what <c>connections.library</c> allows.</summary>
    private static Results<Ok<SignInBegun>, NoContent, ValidationProblem, ProblemHttpResult, ForbidHttpResult> Answer(
        AccessResult<bool> check
    ) =>
        check.Status switch
        {
            AccessStatus.Ok => TypedResults.NoContent(),
            AccessStatus.Invalid => TypedResults.ValidationProblem(check.Errors!),
            _ => TypedResults.Problem(check.Problem, statusCode: StatusCodes.Status409Conflict),
        };

    /// <summary>
    /// Saves the app settings typed for <paramref name="kind"/> as server settings (their locks and checks apply);
    /// what was refused, by <c>app.&lt;id&gt;</c>, or null.
    /// </summary>
    private static async Task<Dictionary<string, string[]>?> SaveAppAsync(
        string kind,
        IReadOnlyDictionary<string, string> values,
        AccessState state,
        SettingsService settings,
        CancellationToken cancellationToken
    )
    {
        var app = ProviderApps.Find(kind)!;
        var prefix = $"connections.{app.Kind}.";
        var changes = values.ToDictionary(
            pair =>
                prefix + app.Fields.First(f => string.Equals(f.Id, pair.Key, StringComparison.OrdinalIgnoreCase)).Id,
            pair => pair.Value.Trim() is { Length: > 0 } value ? (JsonNode?)JsonValue.Create(value) : null
        );
        var (_, errors) = await settings.SaveChangesAsync(
            SettingLevel.Server,
            state.Tenant?.Id,
            null,
            new SettingChanges(changes, null, null),
            null,
            cancellationToken
        );
        return errors?.ToDictionary(
            error =>
                error.Key.StartsWith(prefix, StringComparison.Ordinal)
                    ? "app." + error.Key[prefix.Length..]
                    : error.Key,
            error => error.Value
        );
    }

    private static bool MayGiveGroups(AccessState state, ConnectRequest request) =>
        request.Groups is not { Count: > 0 } || state.Has(Rights.LibraryConnections);
}
