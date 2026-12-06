using System.Globalization;
using System.Text.RegularExpressions;
using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Core.Search;

/// <summary>
/// Parsed search expression. Syntax:
/// <list type="bullet">
/// <item><c>,</c> separates alternatives (OR).</item>
/// <item>a space separates terms that must all match (AND).</item>
/// <item><c>-term</c> excludes names containing <c>term</c>. A <c>-</c> before any other term (<c>-s:</c>, <c>-e:</c>,
/// <c>-w:</c>, <c>-h:</c>, <c>-r:</c>, <c>-d:</c>, <c>-type:</c>, <c>-t:</c>, <c>-special:untagged</c>) finds exactly
/// the files that term doesn't, e.g. <c>-w:1920</c> also finds files whose resolution is not known.</item>
/// <item><c>s:&lt;10mb</c>, <c>s:&gt;=1gb</c>, <c>s:=0b</c>, <c>s:700mb</c> (approximately) filter by size; units b,
/// kb, mb (default), gb, tb.</item>
/// <item><c>e:mp4</c> filters by extension.</item>
/// <item><c>type:image</c>, <c>type:video</c>, <c>type:audio</c>, <c>type:other</c> filter by kind of file, as the
/// listing classifies extensions; several in a group are alternatives, like <c>e:</c>.</item>
/// <item><c>w:&gt;=1920</c>, <c>h:&lt;720</c> filter by the width or height in pixels of images and videos,
/// <c>r:&gt;720x1024</c> by both (each side compared); <c>&lt;</c>, <c>&lt;=</c>, <c>&gt;</c>, <c>&gt;=</c>, <c>=</c>,
/// none = exactly. Files whose resolution is not known never match.</item>
/// <item><c>r:hr</c>, <c>r:lr</c> find the images and videos of high or low resolution, by the thresholds of the HR/LR
/// marks (shorter side, one threshold for images, one for videos).</item>
/// <item><c>d:&gt;10m</c>, <c>d:&lt;=30s</c>, <c>d:1h</c>, <c>d:&gt;1:30:00</c> filter videos and audio by duration;
/// units s, m (default), h, or a clock (<c>m:ss</c>, <c>h:mm:ss</c>); without an operator, about (rounded to the unit).
/// Files whose duration is not known never match.</item>
/// <item>a leading <c>*</c> matches against the whole path instead of the file name.</item>
/// <item><c>t:name</c> or <c>tag:name</c> finds files with a tag named so (name, shorthand or alias), or with any tag
/// inheriting from it (TagStudio's tag search). <c>special:untagged</c> finds files without tags.</item>
/// <item><c>fav:yes</c> / <c>fav:no</c>, <c>rating:4</c>, <c>rating:&gt;=4</c>, <c>rating:none</c> find the searching
/// account's favourites and the files' ratings (<see cref="MarkFilter"/>, <see cref="SearchMarkTerms"/>).</item>
/// <item><c>health:temp</c>, <c>health:badext</c>, <c>health:broken</c>, <c>health:name</c> find temporary files,
/// content that doesn't match its extension, unreadable media and names other systems refuse
/// (<see cref="HealthFilter"/>, <see cref="SearchHealthTerms"/>).</item>
/// <item><c>taken:2024-07</c>, <c>taken:&gt;=2024</c>, <c>taken:2024-07-01..2024-07-31</c>, <c>camera:"X100V"</c>,
/// <c>iso:&gt;3200</c>, <c>gps:yes</c> find pictures and videos by the details read from them
/// (<see cref="PhotoFilter"/>, <see cref="TakenPeriod"/>, <see cref="SearchPhotoTerms"/>).</item>
/// <item><c>artist:"Nina Simone"</c>, <c>album:blue</c>, <c>genre:jazz</c>, <c>year:1994</c>, <c>year:&lt;2000</c>,
/// <c>year:1990..1999</c> find audio files by their tags (<see cref="MusicFilter"/>, <see cref="SearchMusicTerms"/>).
/// </item>
/// <item>double quotes keep spaces and commas in a term: <c>t:"Science Fiction"</c>. In tag names, <c>_</c> also
/// stands for a space.</item>
/// </list>
/// The web client's <c>search-explain.ts</c> (src/Sfe.Web/src/app/library/search-explain) mirrors this parser to
/// put a query into words: change both.
/// </summary>
public sealed record SearchQuery(bool MatchFullPath, IReadOnlyList<SearchGroup> Groups)
{
    /// <summary>Separates alternatives (groups).</summary>
    public const char Or = ',';

    /// <summary>Separates the terms of a group.</summary>
    public const char And = ' ';

    /// <summary>Before a term: the files that term doesn't find.</summary>
    public const char Not = '-';

    /// <summary>Keeps spaces and commas in a term.</summary>
    public const char Quote = '"';

    /// <summary>At the start of the query: terms match the whole path, not the name.</summary>
    public const char FullPathMarker = '*';

    /// <summary>Size term.</summary>
    public const string SizePrefix = "s:";

    /// <summary>Extension term.</summary>
    public const string ExtensionPrefix = "e:";

    /// <summary>Width term.</summary>
    public const string WidthPrefix = "w:";

    /// <summary>Height term.</summary>
    public const string HeightPrefix = "h:";

    /// <summary>Resolution term: both sides, or <c>hr</c> / <c>lr</c>.</summary>
    public const string ResolutionPrefix = "r:";

    /// <summary>Duration term.</summary>
    public const string DurationPrefix = "d:";

    /// <summary>Kind of file term.</summary>
    public const string TypePrefix = "type:";

    /// <summary>Tag term, short and long.</summary>
    public static readonly string[] TagPrefixes = ["t:", "tag:"];

    /// <summary>The term of files without tags.</summary>
    public const string Untagged = "special:untagged";

    /// <summary>The query has no term: it matches every file.</summary>
    public bool IsEmpty => Groups.Count == 0;

    /// <summary>Names of the tags the query refers to.</summary>
    public IEnumerable<string> TagNames =>
        Groups.SelectMany(g => g.Tags).Select(t => t.Name).OfType<string>().Distinct();

    private static readonly Regex SizePattern = new(
        @"^(?<op><=|>=|<|>|=)?(?<num>\d+(?:\.\d+)?)(?<unit>b|kb|mb|gb|tb)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled
    );

    private static readonly Regex PixelsPattern = new(
        @"^(?<op><=|>=|<|>|=)?(?<num>\d{1,9})$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled
    );

    private static readonly Regex ResolutionPattern = new(
        @"^(?<op><=|>=|<|>|=)?(?<width>\d{1,9})x(?<height>\d{1,9})$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled
    );

    private static readonly Regex DurationPattern = new(
        @"^(?<op><=|>=|<|>|=)?(?:(?<num>\d{1,9}(?:\.\d+)?)(?<unit>s|m|h)?|(?<clock>\d{1,6}(?::\d{1,2}){1,2}))$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled
    );

    /// <summary>The longest search taken, in characters.</summary>
    public const int MaxLength = 1000;

    /// <summary>The most terms (words, filters, tags, in all the groups) a search may hold.</summary>
    public const int MaxTerms = 40;

    /// <exception cref="SearchTooLargeException">Over <see cref="MaxLength"/> or <see cref="MaxTerms"/>.</exception>
    public static SearchQuery Parse(string? query)
    {
        query = (query ?? string.Empty).Trim();
        CheckSize(query);
        var matchFullPath = query.StartsWith(FullPathMarker);
        if (matchFullPath)
            query = query.Replace(FullPathMarker.ToString(), string.Empty);

        var groups = SplitOutsideQuotes(query, Or).Select(ParseGroup).Where(g => !g.IsEmpty).ToList();

        return new SearchQuery(matchFullPath, groups);
    }

    /// <summary>Refuses a search whose cost would be many searches' (audit B14).</summary>
    private static void CheckSize(string query)
    {
        if (query.Length > MaxLength)
            throw new SearchTooLargeException($"A search holds at most {MaxLength} characters.");
        var terms = SplitOutsideQuotes(query, Or).Sum(group => SplitOutsideQuotes(group, And).Count());
        if (terms > MaxTerms)
            throw new SearchTooLargeException($"A search holds at most {MaxTerms} words, filters and tags.");
    }

    /// <summary>
    /// Splits on <paramref name="separator"/> except inside double quotes; parts are trimmed, empty ones dropped.
    /// </summary>
    internal static IEnumerable<string> SplitOutsideQuotes(string text, char separator)
    {
        var start = 0;
        var quoted = false;
        for (var i = 0; i <= text.Length; i++)
        {
            if (i < text.Length && text[i] == Quote)
                quoted = !quoted;
            if (i < text.Length && (quoted || text[i] != separator))
                continue;

            var part = text[start..i].Trim();
            if (part.Length > 0)
                yield return part;
            start = i + 1;
        }
    }

    private static string Unquote(string value) => value.Replace(Quote.ToString(), string.Empty);

    private static SearchGroup ParseGroup(string group)
    {
        var include = new List<string>();
        var exclude = new List<string>();
        var filters = new Filters();
        var tags = new List<TagFilter>();
        var excludedFilters = new List<SearchGroup>();

        foreach (var token in SplitOutsideQuotes(group, And))
        {
            var negated = token[0] == Not;
            var body = negated ? token[1..] : token;
            if (TryParseTag(body, negated, out var tag))
            {
                tags.Add(tag);
            }
            else if (negated && IsFilter(body))
            {
                // NOT of the whole term: "-r:1920x1080" is "not both sides", not "neither side"; several "-e:" exclude
                // each one.
                var excludedFilter = new Filters();
                AddFilter(body, excludedFilter);
                var excluded = excludedFilter.ToGroup([], [], [], []);
                if (!excluded.IsEmpty)
                    excludedFilters.Add(excluded);
            }
            else if (!negated && AddFilter(body, filters))
            {
                // Added.
            }
            else if (Unquote(body) is { Length: > 0 } term)
            {
                (negated ? exclude : include).Add(term);
            }
        }

        return filters.ToGroup(include, exclude, tags, excludedFilters);
    }

    /// <summary>The filter terms of a group (or of one negated term) as they are read.</summary>
    private sealed class Filters
    {
        public List<SizeFilter> Sizes { get; } = [];
        public List<string> Extensions { get; } = [];
        public List<DimensionFilter> Dimensions { get; } = [];
        public List<DurationFilter> Durations { get; } = [];
        public List<ResolutionLevel> Levels { get; } = [];
        public List<ItemKind> Kinds { get; } = [];
        public List<MarkFilter> Marks { get; } = [];
        public List<HealthFilter> Health { get; } = [];
        public List<PhotoFilter> Photos { get; } = [];
        public List<MusicFilter> Music { get; } = [];

        public SearchGroup ToGroup(
            List<string> include,
            List<string> exclude,
            List<TagFilter> tags,
            List<SearchGroup> excludedFilters
        ) =>
            new(include, exclude, Sizes, Extensions, tags, Dimensions, excludedFilters, Durations, Levels, Kinds)
            {
                Marks = Marks,
                Health = Health,
                Photos = Photos,
                Music = Music,
            };
    }

    private static readonly string[] FilterPrefixes =
    [
        SizePrefix,
        ExtensionPrefix,
        WidthPrefix,
        HeightPrefix,
        ResolutionPrefix,
        DurationPrefix,
        TypePrefix,
    ];

    private static bool IsFilter(string token) =>
        FilterPrefixes.Any(p => token.StartsWith(p, StringComparison.OrdinalIgnoreCase))
        || MarkFilter.IsMarkTerm(token)
        || HealthFilter.IsHealthTerm(token)
        || PhotoFilter.IsPhotoTerm(token)
        || MusicFilter.IsMusicTerm(token);

    /// <summary>
    /// Adds a size, resolution, duration, extension, type, mark, health, photo details or music filter; false when the
    /// token is none. Malformed ones are ignored.
    /// </summary>
    private static bool AddFilter(string token, Filters filters)
    {
        if (!IsFilter(token))
            return false;

        if (MarkFilter.IsMarkTerm(token))
        {
            if (MarkFilter.TryParse(token, out var mark))
                filters.Marks.Add(mark);
        }
        else if (HealthFilter.IsHealthTerm(token))
        {
            if (HealthFilter.TryParse(token, out var health))
                filters.Health.Add(health);
        }
        else if (PhotoFilter.IsPhotoTerm(token))
        {
            if (PhotoFilter.TryParse(token, out var photo))
                filters.Photos.Add(photo);
        }
        else if (MusicFilter.IsMusicTerm(token))
        {
            if (MusicFilter.TryParse(token, out var music))
                filters.Music.Add(music);
        }
        else if (token.StartsWith(SizePrefix, StringComparison.OrdinalIgnoreCase))
        {
            if (SizeFilter.TryParse(token[SizePrefix.Length..], out var size))
                filters.Sizes.Add(size);
        }
        else if (token.StartsWith(ExtensionPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var extension = token[ExtensionPrefix.Length..].TrimStart('.');
            if (extension.Length > 0)
                filters.Extensions.Add("." + extension);
        }
        else if (token.StartsWith(TypePrefix, StringComparison.OrdinalIgnoreCase))
        {
            if (TryParseKind(token[TypePrefix.Length..], out var kind))
                filters.Kinds.Add(kind);
        }
        else if (token.StartsWith(DurationPrefix, StringComparison.OrdinalIgnoreCase))
        {
            if (DurationFilter.TryParse(token[DurationPrefix.Length..], out var duration))
                filters.Durations.Add(duration);
        }
        else if (
            token.StartsWith(ResolutionPrefix, StringComparison.OrdinalIgnoreCase)
            && TryParseLevel(token[ResolutionPrefix.Length..], out var level)
        )
        {
            filters.Levels.Add(level);
        }
        else
        {
            filters.Dimensions.AddRange(DimensionFilter.Parse(token));
        }
        return true;
    }

    /// <summary><c>hr</c> or <c>lr</c> after <c>r:</c>, in any case.</summary>
    private static bool TryParseLevel(string value, out ResolutionLevel level)
    {
        level = value.ToLowerInvariant() switch
        {
            "hr" => ResolutionLevel.High,
            "lr" => ResolutionLevel.Low,
            _ => (ResolutionLevel)(-1),
        };
        return Enum.IsDefined(level);
    }

    /// <summary>
    /// The kind after <c>type:</c>, in any case; <c>other</c> is every file that is neither image, video nor audio.
    /// </summary>
    private static bool TryParseKind(string value, out ItemKind kind)
    {
        kind = value.ToLowerInvariant() switch
        {
            "image" => ItemKind.Image,
            "video" => ItemKind.Video,
            "audio" => ItemKind.Audio,
            "other" => ItemKind.File,
            _ => ItemKind.Directory,
        };
        return kind != ItemKind.Directory;
    }

    private static bool TryParseTag(string token, bool negated, out TagFilter filter)
    {
        filter = null!;
        if (token.Equals(Untagged, StringComparison.OrdinalIgnoreCase))
        {
            // "untagged" is "not any tag"; "-special:untagged" is "any tag".
            filter = new TagFilter(null, !negated);
            return true;
        }

        var prefix = TagPrefixes.FirstOrDefault(p => token.StartsWith(p, StringComparison.OrdinalIgnoreCase));
        if (prefix is null)
            return false;

        var name = Unquote(token[prefix.Length..]).Trim();
        if (name.Length == 0)
            return false;

        filter = new TagFilter(name, negated);
        return true;
    }

    internal static Match MatchSize(string value) => SizePattern.Match(value);

    internal static Match MatchPixels(string value) => PixelsPattern.Match(value);

    internal static Match MatchResolution(string value) => ResolutionPattern.Match(value);

    internal static Match MatchDuration(string value) => DurationPattern.Match(value);

    // ',' never reaches here as a decimal separator: it separates alternatives.
    internal static double ParseNumber(string value) =>
        double.Parse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
}
