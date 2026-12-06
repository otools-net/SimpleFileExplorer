namespace Otools.Net.Sfe.Core.Search;

/// <summary>What a <see cref="MarkFilter"/> reads.</summary>
public enum MarkKind
{
    /// <summary>The searching account's favourites (<c>fav:</c>).</summary>
    Favourite,

    /// <summary>The files' ratings (<c>rating:</c>).</summary>
    Rating,

    /// <summary>What the searching account watched to the end (<c>watched:</c>).</summary>
    Watched,
}
