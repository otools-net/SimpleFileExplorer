namespace Otools.Net.Sfe.Core.Search;

/// <summary>
/// A term of the library's health: <c>health:temp</c>, <c>health:badext</c>, <c>health:broken</c>,
/// <c>health:name</c> (agents/docs/features/library-health.md).
/// </summary>
/// <param name="Check">What the term looks for.</param>
public sealed record HealthFilter(HealthCheck Check)
{
    /// <summary>Health term.</summary>
    public const string Prefix = "health:";

    private static readonly Dictionary<string, HealthCheck> Words = new(StringComparer.OrdinalIgnoreCase)
    {
        ["temp"] = HealthCheck.Temporary,
        ["badext"] = HealthCheck.BadExtension,
        ["broken"] = HealthCheck.Broken,
        ["name"] = HealthCheck.RefusedName,
    };

    /// <summary>The token is a <c>health:</c> term, well-formed or not.</summary>
    public static bool IsHealthTerm(string token) => token.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>Reads a <c>health:</c> term (the prefix included).</summary>
    /// <returns>false when the token is not one, or names no check (<c>health:good</c>).</returns>
    public static bool TryParse(string token, out HealthFilter filter)
    {
        filter = null!;
        if (!IsHealthTerm(token) || !Words.TryGetValue(token[Prefix.Length..], out var check))
            return false;
        filter = new HealthFilter(check);
        return true;
    }
}
