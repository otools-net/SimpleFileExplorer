namespace Otools.Net.Sfe.Core.Search;

/// <summary>How a size, length or side in pixels is compared with the value of a search term.</summary>
public enum SizeComparison
{
    /// <summary>No operator: about the value, within a tolerance.</summary>
    Approximately,

    /// <summary><c>=</c>: exactly the value.</summary>
    Equal,

    /// <summary><c>&lt;</c>: less than the value.</summary>
    LessThan,

    /// <summary><c>&lt;=</c>: at most the value.</summary>
    LessThanOrEqual,

    /// <summary><c>&gt;</c>: more than the value.</summary>
    GreaterThan,

    /// <summary><c>&gt;=</c>: at least the value.</summary>
    GreaterThanOrEqual,
}
