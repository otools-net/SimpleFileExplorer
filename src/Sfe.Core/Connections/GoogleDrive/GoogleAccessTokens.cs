using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace Otools.Net.Sfe.Core.Connections.GoogleDrive;

/// <summary>
/// The access tokens fetched from Google, kept for the whole server until shortly before they end (an hour), so a
/// request to a connection doesn't ask the token endpoint each time. By a hash of the refresh token: never the token
/// itself as a key. At most <see cref="MaxTokens"/>.
/// </summary>
internal sealed class GoogleAccessTokens(TimeProvider clock)
{
    public const int MaxTokens = 1000;

    /// <summary>A token is given up this long before Google ends it.</summary>
    private static readonly TimeSpan Margin = TimeSpan.FromMinutes(2);

    private readonly ConcurrentDictionary<string, (string Token, DateTimeOffset Until)> _tokens = new();

    /// <summary>
    /// The token kept for <paramref name="refreshToken"/>, else one fetched by <paramref name="fetch"/> (the token
    /// and its lifetime in seconds).
    /// </summary>
    public async Task<string> GetAsync(string refreshToken, Func<Task<(string Token, int Seconds)>> fetch)
    {
        var key = KeyOf(refreshToken);
        var now = clock.GetUtcNow();
        if (_tokens.TryGetValue(key, out var kept) && kept.Until > now)
            return kept.Token;

        var (token, seconds) = await fetch();
        if (_tokens.Count >= MaxTokens)
            Prune(now);
        _tokens[key] = (token, now + TimeSpan.FromSeconds(seconds) - Margin);
        return token;
    }

    /// <summary>Drops the token of <paramref name="refreshToken"/> (refused by the API: fetch another).</summary>
    public void Forget(string refreshToken) => _tokens.TryRemove(KeyOf(refreshToken), out _);

    private void Prune(DateTimeOffset now)
    {
        foreach (var (key, kept) in _tokens)
        {
            if (kept.Until <= now)
                _tokens.TryRemove(key, out _);
        }
        if (_tokens.Count >= MaxTokens)
            _tokens.Clear();
    }

    /// <summary>The account's key in the server's caches: a hash of its refresh token.</summary>
    public static string KeyOf(string refreshToken) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken)));
}
