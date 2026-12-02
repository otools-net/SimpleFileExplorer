using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Otools.Net.Sfe.Core.Logs;

/// <summary>
/// Keeps the log levels written for categories SFE has renamed. A rule of <c>Logging:LogLevel</c> (or of a
/// provider's section, <c>Logging:Console:LogLevel</c>…) naming <c>Sfe…</c>, the categories before the namespaces
/// became <c>Otools.Net.Sfe.*</c>, also applies to <c>Otools.Net.Sfe…</c>; one naming a class moved into another
/// namespace (<see cref="MovedLogCategories"/>) also applies to its new name. A rule naming the new category already
/// wins. Runs each time the options are built, so edits of the settings files are followed.
/// </summary>
public sealed class LegacyLogCategories : IPostConfigureOptions<LoggerFilterOptions>
{
    /// <summary>What the old categories start with.</summary>
    public const string OldPrefix = "Sfe";

    /// <summary>What comes before them now.</summary>
    public const string NewPrefix = "Otools.Net.";

    private readonly IReadOnlyDictionary<string, string> _moved;

    /// <summary>With the classes SFE moved (<see cref="MovedLogCategories.All"/>).</summary>
    public LegacyLogCategories()
        : this(MovedLogCategories.All) { }

    /// <param name="moved">Old full name to new full name, keys compared ignoring case.</param>
    internal LegacyLogCategories(IReadOnlyDictionary<string, string> moved) => _moved = moved;

    /// <inheritdoc/>
    public void PostConfigure(string? name, LoggerFilterOptions options)
    {
        AddCopies(options.Rules, rule =>
            rule.CategoryName?.StartsWith(OldPrefix, StringComparison.OrdinalIgnoreCase) == true
                ? NewPrefix + rule.CategoryName
                : null
        );
        AddCopies(options.Rules, rule =>
            rule.CategoryName is { } category && _moved.TryGetValue(category, out var moved) ? moved : null
        );
    }

    /// <summary>
    /// Adds a copy of each rule <paramref name="renamed"/> gives a new category for, unless a rule names that
    /// category for the same provider already.
    /// </summary>
    private static void AddCopies(IList<LoggerFilterRule> rules, Func<LoggerFilterRule, string?> renamed)
    {
        var copies = rules
            .Select(rule =>
                renamed(rule) is { } category
                    ? new LoggerFilterRule(rule.ProviderName, category, rule.LogLevel, rule.Filter)
                    : null
            )
            .OfType<LoggerFilterRule>()
            .Where(copy => !rules.Any(rule => SameTarget(rule, copy)))
            .ToList();
        foreach (var copy in copies)
            rules.Add(copy);
    }

    private static bool SameTarget(LoggerFilterRule a, LoggerFilterRule b) =>
        string.Equals(a.ProviderName, b.ProviderName, StringComparison.OrdinalIgnoreCase)
        && string.Equals(a.CategoryName, b.CategoryName, StringComparison.OrdinalIgnoreCase);
}
