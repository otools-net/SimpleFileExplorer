using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>
/// What a new public share gives, once checked: its kind, its file or folder or its items (root-relative paths), or
/// its collection's id; or why it can't be made (<see cref="Verdict"/> other than allowed, with <see cref="Error"/>
/// for a refused input).
/// </summary>
internal sealed record ShareTarget(
    PathVerdict Verdict,
    PublicShareKind Kind = PublicShareKind.File,
    string? Path = null,
    IReadOnlyList<string>? Items = null,
    string? Error = null,
    int? CollectionId = null
)
{
    /// <summary>The input can't be shared as it is, for <paramref name="error"/> (400).</summary>
    public static ShareTarget Invalid(string error) => new(PathVerdict.Forbidden, Error: error);

    /// <summary>A path the account doesn't see, or that isn't there (404).</summary>
    public static ShareTarget NotFound { get; } = new(PathVerdict.NotFound);

    /// <summary>A path the account sees but may not share (403).</summary>
    public static ShareTarget Forbidden { get; } = new(PathVerdict.Forbidden);
}
