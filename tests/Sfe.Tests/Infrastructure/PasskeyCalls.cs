using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace Otools.Net.Sfe.Tests.Infrastructure;

/// <summary>
/// The passkey routes as the client calls them (agents/docs/features/passkeys.md), with a
/// <see cref="SoftAuthenticator"/> in place of the browser's: each call answers the response, to read or check.
/// </summary>
public static class PasskeyCalls
{
    /// <summary>The public address the passkey tests give their server.</summary>
    public const string Origin = "https://files.example.com";

    /// <summary>Its RP ID.</summary>
    public const string RpId = "files.example.com";

    /// <summary>An authenticator for <see cref="Origin"/>.</summary>
    public static SoftAuthenticator Authenticator(bool rsa = false) => new(Origin, RpId, rsa);

    /// <summary>The options to add a passkey, asked with <paramref name="password"/>.</summary>
    public static async Task<(HttpStatusCode Status, JsonObject? Options, string Body)> AddOptionsAsync(
        HttpClient account,
        string password,
        CancellationToken cancellationToken
    )
    {
        using var answer = await account.PostAsJsonAsync(
            $"{V1}/me/passkeys/options",
            new { password },
            cancellationToken
        );
        return await ReadAsync(answer, cancellationToken);
    }

    /// <summary>Adds the passkey of <paramref name="authenticator"/>, made with <paramref name="options"/>.</summary>
    public static async Task<(HttpStatusCode Status, JsonObject? Body, string Text)> AddAsync(
        HttpClient account,
        SoftAuthenticator authenticator,
        JsonObject options,
        CancellationToken cancellationToken,
        string name = "Phone"
    )
    {
        var credential = authenticator.Create(options);
        using var answer = await account.PostAsJsonAsync(
            $"{V1}/me/passkeys",
            new JsonObject { ["name"] = name, ["credential"] = credential },
            cancellationToken
        );
        return await ReadAsync(answer, cancellationToken);
    }

    /// <summary>Adds a passkey of <paramref name="authenticator"/>, failing the test when it isn't.</summary>
    public static async Task<int> AddOkAsync(
        HttpClient account,
        SoftAuthenticator authenticator,
        string password,
        CancellationToken cancellationToken
    )
    {
        var (status, options, body) = await AddOptionsAsync(account, password, cancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, status, body);
        var (added, passkey, text) = await AddAsync(account, authenticator, options!, cancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, added, text);
        return passkey!["id"]!.GetValue<int>();
    }

    /// <summary>The options of a sign-in with a passkey.</summary>
    public static async Task<JsonObject> SignInOptionsAsync(HttpClient browser, CancellationToken cancellationToken)
    {
        using var answer = await browser.PostAsync($"{V1}/session/passkey/options", null, cancellationToken);
        var (status, options, body) = await ReadAsync(answer, cancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, status, body);
        return options!;
    }

    /// <summary>Sends <paramref name="credential"/> to sign in.</summary>
    public static async Task<(HttpStatusCode Status, JsonObject? Body, string Text)> SignInAsync(
        HttpClient browser,
        JsonObject credential,
        CancellationToken cancellationToken
    )
    {
        using var answer = await browser.PostAsJsonAsync(
            $"{V1}/session/passkey",
            new JsonObject { ["credential"] = credential.DeepClone() },
            cancellationToken
        );
        return await ReadAsync(answer, cancellationToken);
    }

    /// <summary>A whole sign-in with <paramref name="authenticator"/>'s passkey.</summary>
    public static async Task<(HttpStatusCode Status, JsonObject? Body, string Text)> SignInWithAsync(
        HttpClient browser,
        SoftAuthenticator authenticator,
        CancellationToken cancellationToken
    ) =>
        await SignInAsync(
            browser,
            authenticator.Get(await SignInOptionsAsync(browser, cancellationToken)),
            cancellationToken
        );

    public static async Task<(HttpStatusCode Status, JsonObject? Body, string Text)> ReadAsync(
        HttpResponseMessage answer,
        CancellationToken cancellationToken
    )
    {
        var text = await answer.Content.ReadAsStringAsync(cancellationToken);
        var body = text.StartsWith('{') ? JsonNode.Parse(text) as JsonObject : null;
        return (answer.StatusCode, body, text);
    }
}
