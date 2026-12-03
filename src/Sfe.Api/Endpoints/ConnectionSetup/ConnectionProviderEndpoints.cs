using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Logs;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Core.Settings.Levels;

namespace Otools.Net.Sfe.Api.Endpoints.ConnectionSetup;

/// <summary>
/// How each kind of connection is set up on this server, for its administrators: whether it is offered, the
/// address to register at the provider, the settings of its app (<see cref="ProviderApp"/>), its secret
/// (write-only), and a test. The app's settings are ordinary server settings (<c>connections.dropbox.appKey</c>),
/// saved through <c>PATCH api/settings</c>.
/// </summary>
public static class ConnectionProviderEndpoints
{
    /// <summary>Where a provider sends the browser back after an OAuth sign-in, under the API's base.</summary>
    public const string CallbackPath = "/connections/oauth/callback";

    /// <summary>Maps the connection provider routes (<c>/connections/providers</c>…).</summary>
    public static RouteGroupBuilder MapConnectionProviderEndpoints(this RouteGroupBuilder api)
    {
        var providers = api.MapGroup("/connections/providers").WithTags("Connections");

        providers
            .MapGet("/", List)
            .RequireRight(Rights.ServerSettings)
            .WithName("ListConnectionProviders")
            .WithSummary(
                "Every kind of connection this server knows, set up or not: offered or not, allowed or not, the "
                    + "settings of its app and where its secret comes from (never the secret itself)."
            );

        providers
            .MapGet("/{kind}", Get)
            .RequireRight(Rights.ServerSettings)
            .WithName("GetConnectionProvider")
            .WithSummary(
                "How a kind of connection is set up: offered or not, the return address to register at the "
                    + "provider, the settings of its app, and where its app secret comes from (never the secret "
                    + "itself)."
            );

        providers
            .MapPut("/{kind}/secret", SetSecretAsync)
            .RequireRight(Rights.ServerSettings)
            .WithName("SetConnectionProviderSecret")
            .WithSummary(
                "Sets the secret of the provider's app; kept in a file readable by the server only, never sent back. "
                    + "A secret in the configuration wins over it."
            );

        providers
            .MapDelete("/{kind}/secret", RemoveSecretAsync)
            .RequireRight(Rights.ServerSettings)
            .WithName("RemoveConnectionProviderSecret")
            .WithSummary("Removes the secret typed for the provider's app (sign-ins go on with PKCE alone).");

        providers
            .MapPost("/{kind}/test", TestAsync)
            .RequireRight(Rights.ServerSettings)
            .WithName("TestConnectionProvider")
            .WithSummary("Checks the kind's settings with the provider when it can (app key and secret).");

        return api;
    }

    /// <summary>
    /// The address of <see cref="CallbackPath"/> as the browser reaches this server (forwarded headers and virtual
    /// directory applied): what the administrator registers at the provider, and what a sign-in sends. Unversioned
    /// (<see cref="ApiRoutes.OAuthCallback"/>): the addresses registered before <c>/api/v1</c> keep working.
    /// </summary>
    public static string ReturnAddress(HttpRequest request) =>
        $"{request.Scheme}://{request.Host}{request.PathBase}{ApiRoutes.OAuthCallback}";

    private static Ok<List<ProviderSetupView>> List(
        HttpRequest request,
        ConnectionProviders providers,
        ProviderSecrets secrets,
        SettingLayers settings
    )
    {
        var options = settings.ServerLevel().Connections;
        return TypedResults.Ok(
            providers
                .All.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .Select(p => SetupOf(p, request, secrets, options))
                .ToList()
        );
    }

    private static Results<Ok<ProviderSetupView>, NotFound> Get(
        string kind,
        HttpRequest request,
        ConnectionProviders providers,
        ProviderSecrets secrets,
        SettingLayers settings
    ) =>
        providers.Find(kind) is { } provider
            ? TypedResults.Ok(SetupOf(provider, request, secrets, settings.ServerLevel().Connections))
            : TypedResults.NotFound();

    private static ProviderSetupView SetupOf(
        IConnectionProvider provider,
        HttpRequest request,
        ProviderSecrets secrets,
        ConnectionOptions options
    )
    {
        var app = provider.App;
        string? secret =
            app?.Secret is null ? null
            : ProviderSecrets.InConfiguration(app, options) ? ProviderSetupView.SecretInConfiguration
            : secrets.Get(provider.Kind) is not null ? ProviderSetupView.SecretOnPage
            : ProviderSetupView.NoSecret;
        var allowed = ConnectionProviders.IsAllowed(provider.Kind, options);
        return new ProviderSetupView(
            provider.Kind,
            provider.Name,
            allowed && provider.SignInMethods(options).Count > 0,
            ReturnAddress(request),
            secret,
            provider.Icon,
            allowed,
            [
                .. (app?.Fields ?? []).Select(field => new ProviderSetupField(
                    app!.SettingKey(field),
                    field.Id,
                    field.Label,
                    field.Hint,
                    field.Pattern,
                    options.AppValue(app.Kind, field.Id)
                )),
            ],
            app?.SecretRequired == true
        );
    }

    private static async Task<Results<NoContent, NotFound, ValidationProblem>> SetSecretAsync(
        string kind,
        AppSecretInput input,
        [AsParameters] ProviderSecretServices services
    )
    {
        var (providers, secrets, current, loggers) = services;
        if (providers.Find(kind) is not { App.Secret: not null } provider)
            return TypedResults.NotFound();
        var secret = input.Secret?.Trim() ?? string.Empty;
        if (secret.Length is 0 or > ProviderSecrets.MaxLength || secret.Any(char.IsControl))
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]>
                {
                    ["secret"] =
                    [
                        $"The app secret as the provider shows it (at most {ProviderSecrets.MaxLength} characters).",
                    ],
                }
            );
        }

        secrets.Set(provider.Kind, secret);
        var state = await current.GetAsync();
        loggers
            .CreateLogger(typeof(ConnectionProviderEndpoints))
            .LogSecurityWarning("App secret of {Kind} set by {User}", provider.Kind, state.User?.UserName);
        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, NotFound>> RemoveSecretAsync(
        string kind,
        [AsParameters] ProviderSecretServices services
    )
    {
        var (providers, secrets, current, loggers) = services;
        if (providers.Find(kind) is not { App.Secret: not null } provider)
            return TypedResults.NotFound();

        secrets.Remove(provider.Kind);
        var state = await current.GetAsync();
        loggers
            .CreateLogger(typeof(ConnectionProviderEndpoints))
            .LogInformation("App secret of {Kind} removed by {User}", provider.Kind, state.User?.UserName);
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<ProviderTest>, NotFound>> TestAsync(
        string kind,
        ConnectionProviders providers,
        SettingLayers settings,
        CancellationToken cancellationToken
    ) =>
        providers.Find(kind) is { } provider
            ? TypedResults.Ok(await provider.TestAsync(settings.ServerLevel().Connections, cancellationToken))
            : TypedResults.NotFound();
}
