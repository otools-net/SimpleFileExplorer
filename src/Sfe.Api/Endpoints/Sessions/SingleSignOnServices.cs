using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Security.InstallChecks;
using Otools.Net.Sfe.Api.Security.SignInSteps;
using Otools.Net.Sfe.Core.Access.SingleSignOn;
using Otools.Net.Sfe.Core.Logs;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Options.Accounts;
using Otools.Net.Sfe.Core.Settings.Levels;

namespace Otools.Net.Sfe.Api.Endpoints.Sessions;

/// <summary>What the routes of <see cref="SingleSignOnEndpoints"/> use (bound with <c>[AsParameters]</c>).</summary>
internal sealed record SingleSignOnServices(
    HttpContext Context,
    SettingLayers Layers,
    IConfiguration Configuration,
    OidcSignIns SignIns,
    SingleSignOnAccounts Accounts,
    PendingSingleSignOns Pending,
    ILoggerFactory Loggers
)
{
    /// <summary>The sign-in page's query parameter naming why a sign-in with the provider failed.</summary>
    public const string ErrorParameter = "sso";

    public ILogger Logger => Loggers.CreateLogger(typeof(SingleSignOnEndpoints));

    /// <summary>The server's single sign-on settings and public address, as saved now.</summary>
    public (SingleSignOnOptions Options, string? PublicAddress) Settings()
    {
        var server = Layers.ServerLevel();
        return (server.SingleSignOn, server.PublicAddress);
    }

    /// <summary>Why nobody can sign in with the provider now; null when they can.</summary>
    public string? Problem() => ProblemOf(Layers.ServerLevel(), Configuration);

    /// <summary>
    /// Why nobody can sign in with the provider with <paramref name="server"/>'s settings: off, a Local server (this
    /// computer only), or something missing (<see cref="SingleSignOnOptions.Problem"/>); null when they can.
    /// </summary>
    public static string? ProblemOf(SfeOptions server, IConfiguration configuration)
    {
        if (!server.SingleSignOn.Enabled)
            return "Single sign-on is off.";
        return ServerModes.IsLocal(configuration)
            ? "SFE is in Local mode: only this computer's administrators sign in, with their password."
            : server.SingleSignOn.Problem(server.PublicAddress);
    }

    /// <summary>
    /// The browser sent to the sign-in page with <paramref name="error"/>'s code; <paramref name="detail"/> (never a
    /// token, code or secret) goes to the log with the address.
    /// </summary>
    public RedirectHttpResult Refused(SingleSignOnError error, string detail)
    {
        Logger.LogSecurityWarning(
            "Single sign-on refused from {Address}: {Detail}",
            Context.Connection.RemoteIpAddress?.ToString(),
            detail
        );
        return TypedResults.Redirect($"{Context.Request.PathBase}/login?{ErrorParameter}={CodeOf(error)}");
    }

    /// <summary>The word the sign-in page reads for <paramref name="error"/>.</summary>
    public static string CodeOf(SingleSignOnError error) =>
        error switch
        {
            SingleSignOnError.Refused => "refused",
            SingleSignOnError.Expired => "expired",
            SingleSignOnError.NoAccount => "no-account",
            SingleSignOnError.Disabled => "disabled",
            SingleSignOnError.LocalAdministratorsOnly => "local-administrators-only",
            _ => "failed",
        };

    /// <summary>
    /// The request reached the server at <paramref name="origin"/>'s host and virtual directory (the scheme aside: a
    /// proxy may hide it), so the sign-in's cookie will come back with the provider's redirect.
    /// </summary>
    public static bool IsOrigin(HttpRequest request, string origin)
    {
        var address = new Uri(origin + "/");
        var here = $"{request.Host.Value}{request.PathBase}/";
        return string.Equals(here, address.Authority + address.AbsolutePath, StringComparison.OrdinalIgnoreCase);
    }
}
