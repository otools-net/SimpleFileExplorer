using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;

namespace Otools.Net.Sfe.Core.Connections.GoogleDrive;

/// <summary>
/// Google's OAuth 2.0 for a web server app with PKCE: the address of the consent page (the browser goes there, the
/// server never does), and the token endpoint, which turns the code into a refresh token and the refresh token into
/// access tokens. Google has no code to copy any more (the "out of band" flow ended in 2022): the redirect only.
/// </summary>
internal static class GoogleOAuth
{
    public const string AuthorizeEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";
    public const string TokenEndpoint = "https://oauth2.googleapis.com/token";

    /// <summary>All of the account's Drive, its shared drives included: what a file explorer needs.</summary>
    public const string Scope = "https://www.googleapis.com/auth/drive";

    /// <summary>A PKCE verifier: 43 characters of base64url (RFC 7636), kept by the server until the return.</summary>
    public static string NewVerifier() => Base64Url(RandomNumberGenerator.GetBytes(32));

    /// <summary>
    /// The consent page: offline access with the consent asked again, so Google always answers a refresh token
    /// (it gives one only at the first consent otherwise).
    /// </summary>
    public static string AuthorizeAddress(string clientId, string returnAddress, string state, string verifier)
    {
        var challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        var query = new Dictionary<string, string>
        {
            ["client_id"] = clientId,
            ["redirect_uri"] = returnAddress,
            ["response_type"] = "code",
            ["scope"] = Scope,
            ["access_type"] = "offline",
            ["prompt"] = "consent",
            ["include_granted_scopes"] = "false",
            ["state"] = state,
            ["code_challenge"] = challenge,
            ["code_challenge_method"] = "S256",
        };
        return AuthorizeEndpoint
            + "?"
            + string.Join("&", query.Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value)}"));
    }

    /// <summary>
    /// The code brought back, turned into tokens (the refresh token is the connection's credentials).
    /// </summary>
    public static Task<GoogleTokenAnswer> ExchangeCodeAsync(
        HttpClient http,
        GoogleClient app,
        string code,
        string returnAddress,
        string verifier,
        CancellationToken cancellationToken
    ) =>
        PostAsync(
            http,
            new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["code"] = code,
                ["client_id"] = app.Id,
                ["client_secret"] = app.Secret,
                ["redirect_uri"] = returnAddress,
                ["code_verifier"] = verifier,
            },
            cancellationToken
        );

    /// <summary>A new access token for <paramref name="refreshToken"/>, and its lifetime in seconds.</summary>
    public static async Task<(string Token, int Seconds)> RefreshAsync(
        HttpClient http,
        GoogleClient app,
        string refreshToken,
        CancellationToken cancellationToken
    )
    {
        var answer = await PostAsync(
            http,
            new Dictionary<string, string>
            {
                ["grant_type"] = "refresh_token",
                ["refresh_token"] = refreshToken,
                ["client_id"] = app.Id,
                ["client_secret"] = app.Secret,
            },
            cancellationToken
        );
        if (string.IsNullOrEmpty(answer.AccessToken))
            throw new RemoteStorageException(RemoteErrorKind.Unavailable, "Google gave no access token.");
        return (answer.AccessToken, answer.ExpiresIn ?? 3600);
    }

    private static async Task<GoogleTokenAnswer> PostAsync(
        HttpClient http,
        Dictionary<string, string> form,
        CancellationToken cancellationToken
    )
    {
        try
        {
            using var content = new FormUrlEncodedContent(form);
            using var response = await http.PostAsync(TokenEndpoint, content, cancellationToken);
            var answer = await ReadAsync(response, cancellationToken);
            if (!response.IsSuccessStatusCode || answer is null || answer.Error is not null)
                throw GoogleDriveErrors.FromTokenAnswer(response, answer?.Error);
            return answer;
        }
        catch (Exception error) when (GoogleDriveErrors.Map(error) is { } mapped)
        {
            throw mapped;
        }
    }

    private static async Task<GoogleTokenAnswer?> ReadAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken
    )
    {
        // An error without JSON (a proxy's page) is told by its status alone.
        if (response.Content.Headers.ContentType?.MediaType?.Contains("json", StringComparison.Ordinal) != true)
            return null;
        return await response.Content.ReadFromJsonAsync<GoogleTokenAnswer>(GoogleDriveApi.Json, cancellationToken);
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
