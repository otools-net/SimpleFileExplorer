using System.Collections.Frozen;

namespace Otools.Net.Sfe.Core.Access.Passwords;

/// <summary>
/// What a new password of a local account must be (audit B3): long enough (longer for administrators), not one of the
/// commonest passwords, which guessers try first (<c>CommonPasswords/</c>: 10 000 of them, read once), not the
/// account's own name. Passwords set before keep working: a sign-in with one that fails these rules is told so
/// (<see cref="Error"/> on the password just typed), never refused.
/// </summary>
public static class PasswordRules
{
    /// <summary>The longest password taken: hashing is costly, a megabyte-long one shouldn't be.</summary>
    public const int MaxLength = 1000;

    /// <summary>The list's name among the assembly's resources (Sfe.Core.csproj).</summary>
    internal const string CommonPasswordsResource = "common-passwords.txt";

    private static readonly Lazy<FrozenSet<string>> Common = new(LoadCommon);

    /// <summary>Why <paramref name="password"/> can't be one, or null when it can.</summary>
    /// <param name="password">The password asked for.</param>
    /// <param name="userName">The account's name, which the password may not be.</param>
    /// <param name="minimum">The shortest length for this account (<see cref="MinimumFor"/>).</param>
    public static string? Error(string? password, string? userName, int minimum)
    {
        minimum = Math.Max(1, minimum);
        if (string.IsNullOrEmpty(password) || password.Length < minimum)
            return $"The password needs at least {minimum} characters.";
        if (password.Length > MaxLength)
            return $"The password can have at most {MaxLength} characters.";
        if (
            userName is { Length: > 0 }
            && string.Equals(password.Trim(), userName.Trim(), StringComparison.OrdinalIgnoreCase)
        )
        {
            return "The password can't be the account's name.";
        }
        return IsCommon(password)
            ? "This password is one of the most used, which are tried first: choose another."
            : null;
    }

    /// <summary>
    /// The shortest password of an account: <paramref name="minimum"/>, or for an administrator (server
    /// administrator, member of a space's Administrators) the longer <paramref name="administratorMinimum"/>.
    /// </summary>
    public static int MinimumFor(bool administrator, int minimum, int administratorMinimum) =>
        administrator ? Math.Max(minimum, administratorMinimum) : minimum;

    /// <summary>Whether <paramref name="password"/> is among the commonest ones, whatever its case.</summary>
    public static bool IsCommon(string password) => Common.Value.Contains(password.Trim().ToLowerInvariant());

    private static FrozenSet<string> LoadCommon()
    {
        using var stream = typeof(PasswordRules).Assembly.GetManifestResourceStream(CommonPasswordsResource)
            ?? throw new InvalidOperationException($"{CommonPasswordsResource} is not built into Sfe.Core.");
        using var reader = new StreamReader(stream);
        var words = new List<string>();
        while (reader.ReadLine() is { } line)
        {
            if (line.Trim() is { Length: > 0 } word)
                words.Add(word);
        }
        return words.ToFrozenSet(StringComparer.Ordinal);
    }
}
