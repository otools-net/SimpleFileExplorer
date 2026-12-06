using Microsoft.AspNetCore.Mvc;

namespace Otools.Net.Sfe.Api.Endpoints.Sessions;

/// <summary>What the sign-in page's button asks (<c>session/sso/start</c>, bound with <c>[AsParameters]</c>).</summary>
/// <param name="Return">A path of the app to open once signed in (<c>/browse/…</c>); anything else opens its
/// start.</param>
/// <param name="Remember">Keep the session after the browser closes.</param>
/// <param name="Hop">1 once the browser was sent to the server's public address: never sent there twice.</param>
internal sealed record SingleSignOnStartQuery(
    [FromQuery(Name = "return")] string? Return,
    [FromQuery(Name = "remember")] bool Remember = false,
    [FromQuery(Name = "hop")] int Hop = 0
)
{
    /// <summary>The longest return path kept.</summary>
    public const int MaxReturnLength = 2000;

    /// <summary>The same request at the public address, marked as sent there.</summary>
    public string Again() =>
        $"?return={Uri.EscapeDataString(LocalPath(Return))}&remember={(Remember ? "true" : "false")}&hop=1";

    /// <summary>
    /// <paramref name="path"/> when it is a path of this app (<c>/…</c>, not <c>//</c> nor <c>/\</c>, no control
    /// character): never another site after sign-in; else <c>/</c>.
    /// </summary>
    public static string LocalPath(string? path) =>
        path is { Length: > 0 and <= MaxReturnLength }
        && path[0] == '/'
        && (path.Length == 1 || path[1] != '/')
        && !path.Any(c => char.IsControl(c) || c == '\\')
            ? path
            : "/";
}

/// <summary>What the provider's redirect brings back (bound with <c>[AsParameters]</c>).</summary>
/// <param name="Code">The code to exchange for the person's tokens.</param>
/// <param name="State">The sign-in it ends.</param>
/// <param name="Error">Set when the person refused at the provider, or it failed (RFC 6749 §4.1.2.1).</param>
/// <param name="ErrorDescription">The provider's words about it: for the log only.</param>
internal sealed record SingleSignOnAnswer(
    [FromQuery(Name = "code")] string? Code,
    [FromQuery(Name = "state")] string? State,
    [FromQuery(Name = "error")] string? Error,
    [FromQuery(Name = "error_description")] string? ErrorDescription
)
{
    /// <summary>The provider's error for the log: its code and words, printable and cut short.</summary>
    public string Described(string error) =>
        Core.Access.SingleSignOn.OidcClient.Printable(
            ErrorDescription is null ? error : $"{error}: {ErrorDescription}"
        );
}
