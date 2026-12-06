using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.IdentityModel.Tokens;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.Outbound;
using Otools.Net.Sfe.Core.Options.Accounts;

namespace Otools.Net.Sfe.Core.Access.SingleSignOn;

/// <summary>
/// The server's calls to the provider, all through <see cref="OutboundPolicy"/> (https only, no redirect followed,
/// public addresses unless <see cref="SingleSignOnOptions.AllowPrivateAddresses"/>): its discovery document (kept an
/// hour), its keys (fetched again at most every <see cref="KeysRefresh"/>), the code's exchange and the user info.
/// Answers are read up to <see cref="MaxAnswerBytes"/>.
/// </summary>
public sealed class OidcClient(OutboundPolicy outbound, TimeProvider clock)
{
    /// <summary>The largest answer read from the provider.</summary>
    public const int MaxAnswerBytes = 1024 * 1024;

    /// <summary>How long a discovery document is kept.</summary>
    public static readonly TimeSpan DiscoveryLifetime = TimeSpan.FromHours(1);

    /// <summary>The keys are fetched again at most this often (a key unknown to them asks for it).</summary>
    public static readonly TimeSpan KeysRefresh = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<string, (DateTimeOffset Until, OidcProvider Provider)> _providers = new();
    private readonly ConcurrentDictionary<string, (DateTimeOffset Fetched, JsonWebKeySet Keys)> _keys = new();
    private readonly ConcurrentDictionary<bool, HttpClient> _clients = new();

    /// <summary>The provider of <paramref name="options"/>, from its discovery document, checked.</summary>
    /// <param name="options">The settings.</param>
    /// <param name="fresh">Fetch it again even when it is kept (the administrators' Test).</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="SingleSignOnException">Unreachable, or not a usable document.</exception>
    public async Task<OidcProvider> DiscoverAsync(
        SingleSignOnOptions options,
        bool fresh,
        CancellationToken cancellationToken
    )
    {
        var issuer = options.IssuerBase
            ?? throw new SingleSignOnException(SingleSignOnError.Failed, "No issuer is set for single sign-on.");
        var key = $"{options.AllowPrivateAddresses}|{issuer}";
        if (!fresh && _providers.TryGetValue(key, out var kept) && kept.Until > clock.GetUtcNow())
            return kept.Provider;

        var address = new Uri(issuer + "/.well-known/openid-configuration");
        using var document = await GetJsonAsync(options, address, null, "discovery document", cancellationToken);
        var provider = DiscoveryDocument.Read(document.RootElement, issuer);
        _providers[key] = (clock.GetUtcNow() + DiscoveryLifetime, provider);
        return provider;
    }

    /// <summary>The provider's signing keys; fetched again when <paramref name="refresh"/> and old enough.</summary>
    /// <exception cref="SingleSignOnException">Unreachable, or no key set.</exception>
    public async Task<JsonWebKeySet> KeysAsync(
        SingleSignOnOptions options,
        OidcProvider provider,
        bool refresh,
        CancellationToken cancellationToken
    )
    {
        var key = provider.JwksUri.AbsoluteUri;
        var now = clock.GetUtcNow();
        if (_keys.TryGetValue(key, out var kept) && (!refresh || now - kept.Fetched < KeysRefresh))
            return kept.Keys;

        using var document = await GetJsonAsync(options, provider.JwksUri, null, "keys", cancellationToken);
        JsonWebKeySet keys;
        try
        {
            keys = new JsonWebKeySet(document.RootElement.GetRawText());
        }
        catch (ArgumentException error)
        {
            throw new SingleSignOnException(SingleSignOnError.Failed, "The provider's keys can't be read.", error);
        }
        if (keys.GetSigningKeys().Count == 0)
            throw new SingleSignOnException(SingleSignOnError.Failed, "The provider's key set holds no signing key.");
        _keys[key] = (now, keys);
        return keys;
    }

    /// <summary>The code exchanged for the provider's tokens (RFC 6749 §4.1.3, with the PKCE verifier).</summary>
    /// <exception cref="SingleSignOnException">Refused by the provider, or no ID token.</exception>
    public async Task<(string IdToken, string? AccessToken)> RedeemAsync(
        SingleSignOnOptions options,
        OidcProvider provider,
        TokenRequest request,
        CancellationToken cancellationToken
    )
    {
        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = request.Code,
            ["redirect_uri"] = request.RedirectUri,
            ["code_verifier"] = request.Verifier,
            ["client_id"] = options.ClientId!.Trim(),
        };
        using var message = new HttpRequestMessage(HttpMethod.Post, provider.TokenEndpoint);
        if (request.Secret is { } secret && provider.SecretInBody)
            form["client_secret"] = secret;
        else if (request.Secret is { } basic)
            message.Headers.Authorization = BasicOf(options.ClientId!.Trim(), basic);
        message.Content = new FormUrlEncodedContent(form);

        using var document = await SendAsync(options, message, "token endpoint", cancellationToken);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || Text(root, "id_token") is not { Length: > 0 } idToken)
        {
            throw new SingleSignOnException(
                SingleSignOnError.Refused,
                "The provider's token endpoint gave no ID token (is the openid scope asked?)."
            );
        }
        return (idToken, Text(root, "access_token"));
    }

    /// <summary>The person's claims from the user info endpoint; null when the provider has none.</summary>
    /// <exception cref="SingleSignOnException">Unreachable or refused.</exception>
    public async Task<JsonDocument?> UserInfoAsync(
        SingleSignOnOptions options,
        OidcProvider provider,
        string accessToken,
        CancellationToken cancellationToken
    )
    {
        if (provider.UserInfoEndpoint is not { } address)
            return null;
        var bearer = new AuthenticationHeaderValue("Bearer", accessToken);
        return await GetJsonAsync(options, address, bearer, "user info endpoint", cancellationToken);
    }

    /// <summary>
    /// HTTP Basic as RFC 6749 §2.3.1 writes it: the id and the secret form-encoded first.
    /// </summary>
    private static AuthenticationHeaderValue BasicOf(string clientId, string secret)
    {
        var pair = $"{Uri.EscapeDataString(clientId)}:{Uri.EscapeDataString(secret)}";
        return new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(pair)));
    }

    private async Task<JsonDocument> GetJsonAsync(
        SingleSignOnOptions options,
        Uri address,
        AuthenticationHeaderValue? authorization,
        string what,
        CancellationToken cancellationToken
    )
    {
        using var message = new HttpRequestMessage(HttpMethod.Get, address);
        message.Headers.Authorization = authorization;
        return await SendAsync(options, message, what, cancellationToken);
    }

    /// <summary>
    /// Sends <paramref name="message"/>; its JSON answer, or why not (<paramref name="what"/> names it).
    /// </summary>
    private async Task<JsonDocument> SendAsync(
        SingleSignOnOptions options,
        HttpRequestMessage message,
        string what,
        CancellationToken cancellationToken
    )
    {
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        var client = _clients.GetOrAdd(options.AllowPrivateAddresses, privateAddresses =>
            outbound.CreateClient(new OutboundRule([], privateAddresses))
        );
        try
        {
            using var response = await client.SendAsync(
                message,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken
            );
            var document = await ReadJsonAsync(response, what, cancellationToken);
            if (response.IsSuccessStatusCode)
                return document;
            using (document)
                throw Answered(response, document, what);
        }
        catch (RemoteStorageException error)
        {
            throw new SingleSignOnException(SingleSignOnError.Failed, $"The provider's {what}: {error.Message}", error);
        }
        catch (HttpRequestException error)
        {
            throw new SingleSignOnException(
                SingleSignOnError.Failed,
                $"The provider's {what} can't be reached: {error.Message}",
                error
            );
        }
    }

    /// <summary>
    /// The error of a provider's refusal, with its OAuth error code when it gave one (never its text).
    /// </summary>
    private static SingleSignOnException Answered(HttpResponseMessage response, JsonDocument document, string what)
    {
        var code = document.RootElement.ValueKind == JsonValueKind.Object ? Text(document.RootElement, "error") : null;
        var said = code is null ? string.Empty : $" ({Printable(code)})";
        return new SingleSignOnException(
            SingleSignOnError.Refused,
            $"The provider's {what} answered {(int)response.StatusCode}{said}."
        );
    }

    private static async Task<JsonDocument> ReadJsonAsync(
        HttpResponseMessage response,
        string what,
        CancellationToken cancellationToken
    )
    {
        if (response.Content.Headers.ContentLength > MaxAnswerBytes)
            throw TooLong(what);
        await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var copy = new MemoryStream();
        var buffer = new byte[16 * 1024];
        int read;
        while ((read = await body.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (copy.Length + read > MaxAnswerBytes)
                throw TooLong(what);
            copy.Write(buffer, 0, read);
        }
        try
        {
            return JsonDocument.Parse(copy.ToArray());
        }
        catch (JsonException error)
        {
            var status = (int)response.StatusCode;
            throw new SingleSignOnException(
                response.IsSuccessStatusCode ? SingleSignOnError.Failed : SingleSignOnError.Refused,
                $"The provider's {what} answered {status} with no JSON (is the issuer address right?).",
                error
            );
        }
    }

    private static SingleSignOnException TooLong(string what) =>
        new(SingleSignOnError.Failed, $"The provider's {what} sent more than {MaxAnswerBytes / 1024} KB.");

    /// <summary>A string member of <paramref name="element"/>; null when missing or not a string.</summary>
    internal static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>A provider's word for the log: 100 characters at most, nothing but printable ASCII.</summary>
    public static string Printable(string text) => new(text.Where(c => c is >= ' ' and <= '~').Take(100).ToArray());
}
