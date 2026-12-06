using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Endpoints.Sessions;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Access.SingleSignOn;
using Otools.Net.Sfe.Core.Logs;

namespace Otools.Net.Sfe.Api.Endpoints.Administration;

/// <summary>
/// Single sign-on on this server, for its administrators (Administration › System › Single sign-on): where it stands,
/// the client secret (write-only), and a test of the provider with the settings saved. The settings are ordinary
/// server settings (<c>singleSignOn.*</c>), saved through <c>PATCH api/settings</c>
/// (agents/docs/features/single-sign-on.md §6).
/// </summary>
public static class SingleSignOnSetupEndpoints
{
    /// <summary>Maps the single sign-on routes (<c>/sso</c>…).</summary>
    public static RouteGroupBuilder MapSingleSignOnSetupEndpoints(this RouteGroupBuilder api)
    {
        var sso = api.MapGroup("/sso").WithTags("Single sign-on");

        sso.MapGet("/", Status)
            .RequireRight(Rights.ServerSettings)
            .WithName("GetSingleSignOnStatus")
            .WithSummary(
                "Whether people can sign in with the provider, what is missing, the address to register at the "
                    + "provider, and where the client secret comes from (never the secret itself)."
            );

        sso.MapPut("/secret", SetSecretAsync)
            .RequireRight(Rights.ServerSettings)
            .SessionOnly()
            .WithName("SetSingleSignOnSecret")
            .WithSummary(
                "Sets the client secret; kept protected in a file readable by the server only, never sent back. A "
                    + "secret in the configuration (Sfe:SingleSignOn:ClientSecret) wins over it."
            );

        sso.MapDelete("/secret", RemoveSecretAsync)
            .RequireRight(Rights.ServerSettings)
            .SessionOnly()
            .WithName("RemoveSingleSignOnSecret")
            .WithSummary("Removes the client secret typed on the administration page.");

        sso.MapPost("/test", TestAsync)
            .RequireRight(Rights.ServerSettings)
            .RequireRateLimiting(RequestLimits.TestSingleSignOn)
            .WithName("TestSingleSignOn")
            .WithSummary(
                "Checks the provider with the settings saved: its discovery document fetched and checked, its keys "
                    + "read. 5 a minute per caller."
            );

        return api;
    }

    private static Ok<SingleSignOnStatusView> Status([AsParameters] SingleSignOnSetupServices services)
    {
        var server = services.Layers.ServerLevel();
        var options = server.SingleSignOn;
        var secret =
            !string.IsNullOrEmpty(options.ClientSecret) ? SingleSignOnStatusView.SecretInConfiguration
            : services.Secret.Get() is not null ? SingleSignOnStatusView.SecretOnPage
            : SingleSignOnStatusView.NoSecret;
        var redirect = Core.Mail.PublicAddresses.IsAddress(server.PublicAddress)
            ? server.PublicAddress!.Trim().TrimEnd('/') + ApiRoutes.SingleSignOnCallback
            : null;
        var problem = SingleSignOnServices.ProblemOf(server, services.Configuration);
        return TypedResults.Ok(
            new SingleSignOnStatusView(problem is null, problem, secret, redirect, options.AllowPrivateAddresses)
        );
    }

    private static async Task<Results<NoContent, ValidationProblem>> SetSecretAsync(
        ClientSecretInput input,
        [AsParameters] SingleSignOnSetupServices services
    )
    {
        var secret = input.Secret?.Trim() ?? string.Empty;
        if (secret.Length is 0 or > ClientSecret.MaxLength || secret.Any(char.IsControl))
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]>
                {
                    ["secret"] =
                    [
                        $"The client secret as the provider gives it, at most {ClientSecret.MaxLength} characters.",
                    ],
                }
            );
        }

        services.Secret.Set(secret);
        await LogAsync(services, "Single sign-on client secret set by {User}");
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> RemoveSecretAsync([AsParameters] SingleSignOnSetupServices services)
    {
        services.Secret.Remove();
        await LogAsync(services, "Single sign-on client secret removed by {User}");
        return TypedResults.NoContent();
    }

    private static async Task<Ok<SingleSignOnTestView>> TestAsync(
        [AsParameters] SingleSignOnSetupServices services,
        CancellationToken cancellationToken
    )
    {
        var server = services.Layers.ServerLevel();
        var options = server.SingleSignOn;
        List<string> passed = [];
        if (options.Problem(server.PublicAddress) is { } missing)
            return TypedResults.Ok(new SingleSignOnTestView(false, missing, passed));
        try
        {
            var provider = await services.Client.DiscoverAsync(options, fresh: true, cancellationToken);
            passed.Add($"The provider's discovery document was read: it names the issuer {provider.Issuer}.");
            var keys = await services.Client.KeysAsync(options, provider, refresh: true, cancellationToken);
            passed.Add($"The provider's signing keys were read ({keys.GetSigningKeys().Count}).");
        }
        catch (SingleSignOnException error)
        {
            return TypedResults.Ok(new SingleSignOnTestView(false, error.Message, passed));
        }

        passed.Add(
            services.Secret.Of(options) is null
                ? "No client secret is set: SFE signs in as a public client, which the provider must allow."
                : "A client secret is set: the provider checks it when people sign in."
        );
        return TypedResults.Ok(new SingleSignOnTestView(true, null, passed));
    }

    /// <summary>A security line: who changed the client secret (<paramref name="message"/> names {User}).</summary>
    private static async Task LogAsync(SingleSignOnSetupServices services, string message)
    {
        var state = await services.Current.GetAsync();
        services
            .Loggers.CreateLogger(typeof(SingleSignOnSetupEndpoints))
            .LogSecurityWarning(message, state.User?.UserName);
    }
}
