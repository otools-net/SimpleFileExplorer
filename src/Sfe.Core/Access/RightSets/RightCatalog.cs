using static Otools.Net.Sfe.Core.Access.RightSets.RightBuilders;

namespace Otools.Net.Sfe.Core.Access.RightSets;

/// <summary>Every right of the server, with what the rights page says of it.</summary>
public static class RightCatalog
{
    /// <summary>Every right, in the order the rights page lists them.</summary>
    public static IReadOnlyList<RightDefinition> All { get; } =
    [
        .. LibraryRights.All,
        .. ShareRights.All,
        .. WebDavRights.All,
        .. WebhookRights.All,
        .. IndexRights.All,
        .. TaskRights.All,
        .. SettingsRights.All,
        .. AccountRights.All,
        .. ServerRights.All,
        .. ConnectionRights.All,
        .. AccessTokenRights.All,
        Server(
            Rights.Backup,
            R,
            "Download backups",
            "Download a backup of the databases and configuration files. It holds password hashes and connection "
                + "strings."
        ),
    ];

    /// <summary>Selector naming every right that changes something (<see cref="RightKind.Write"/>).</summary>
    public const string WriteSelector = "kind:write";

    /// <summary>
    /// Selector naming every right that changes the library's files on disk
    /// (<see cref="RightDefinition.ChangesFiles"/>).
    /// </summary>
    public const string FileWriteSelector = "folder:write";

    /// <summary>
    /// The latest revision of the catalog: one more each time rights are added (their
    /// <see cref="RightDefinition.Since"/>). 0 is the catalog of 1.34.0, the first with rights.
    /// </summary>
    public static int Revision { get; } = All.Max(r => r.Since);

    private static readonly Dictionary<string, RightDefinition> ById = All.ToDictionary(
        r => r.Id,
        StringComparer.Ordinal
    );

    /// <summary>The rights granted to a space's groups.</summary>
    public static IEnumerable<RightDefinition> TenantRights => All.Where(r => r.Scope == RightScope.Tenant);

    /// <summary>The right of that id; null when there is none.</summary>
    public static RightDefinition? Find(string id) => ById.GetValueOrDefault(id);

    /// <summary>Whether the right of that id is granted to a space's groups.</summary>
    public static bool IsTenantRight(string id) => Find(id) is { Scope: RightScope.Tenant };

    /// <summary>
    /// <paramref name="pattern"/> names <paramref name="right"/>: equal (ignoring case), a prefix ending with <c>*</c>
    /// (<c>files.*</c>; <c>*</c> alone names every right), or a selector: <see cref="WriteSelector"/>,
    /// <see cref="FileWriteSelector"/>.
    /// </summary>
    public static bool Matches(string pattern, string right)
    {
        var trimmed = pattern.Trim();
        if (string.Equals(trimmed, WriteSelector, StringComparison.OrdinalIgnoreCase))
            return Find(right) is { Kind: RightKind.Write };
        if (string.Equals(trimmed, FileWriteSelector, StringComparison.OrdinalIgnoreCase))
            return Find(right) is { ChangesFiles: true };
        return MatchesName(trimmed, right);
    }

    /// <summary>
    /// Whether one of <paramref name="patterns"/> names <paramref name="right"/> (<see cref="Matches"/>).
    /// </summary>
    public static bool MatchesAny(IEnumerable<string> patterns, string right) => patterns.Any(p => Matches(p, right));

    /// <summary>
    /// <paramref name="pattern"/> names <paramref name="name"/> by its text alone: equal (ignoring case), or a prefix
    /// ending with <c>*</c>. Shared with setting keys (<see cref="Settings.SettingCatalog.Matches"/>).
    /// </summary>
    public static bool MatchesName(string pattern, string name)
    {
        var trimmed = pattern.Trim();
        return trimmed.EndsWith('*')
            ? name.StartsWith(trimmed[..^1], StringComparison.OrdinalIgnoreCase)
            : string.Equals(trimmed, name, StringComparison.OrdinalIgnoreCase);
    }
}
