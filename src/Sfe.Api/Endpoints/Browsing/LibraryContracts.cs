using Microsoft.AspNetCore.Mvc;

namespace Otools.Net.Sfe.Api.Endpoints.Browsing;

/// <param name="Paths">Folders to describe, relative to the library root.</param>
public sealed record FolderCoversRequest(IReadOnlyList<string>? Paths);

/// <param name="Path">File, relative to the library root.</param>
public sealed record FileLinkRequest(string? Path);

/// <param name="Animated">The picture has more than one frame.</param>
public sealed record ImageAnimationInfo(bool Animated);

/// <summary>A page of a folder (<c>GET api/browse</c>).</summary>
public sealed record BrowseQuery(
    [FromQuery(Name = "path")] string? Path = null,
    [FromQuery(Name = "offset")] int Offset = 0,
    [FromQuery(Name = "limit")] int? Limit = null,
    [FromQuery(Name = "sort")] string? Sort = null,
    [FromQuery(Name = "desc")] bool Desc = false,
    [FromQuery(Name = "folderOrder")] bool FolderOrder = false,
    [FromQuery(Name = "nameFilter")] string? NameFilter = null
);

/// <summary>A page of a folder's sub-folders (<c>GET api/browse/folders</c>).</summary>
public sealed record SubFolderQuery(
    [FromQuery(Name = "path")] string? Path = null,
    [FromQuery(Name = "after")] string? After = null,
    [FromQuery(Name = "limit")] int? Limit = null
);

/// <summary>A page of a search of the library (<c>GET api/search</c>).</summary>
public sealed record LibrarySearchQuery(
    [FromQuery(Name = "q")] string? Q = null,
    [FromQuery(Name = "path")] string? Path = null,
    [FromQuery(Name = "after")] string? After = null,
    [FromQuery(Name = "limit")] int? Limit = null,
    [FromQuery(Name = "sort")] string? Sort = null,
    [FromQuery(Name = "desc")] bool Desc = false,
    [FromQuery(Name = "picturesAndVideos")] bool PicturesAndVideos = false
);

/// <summary>The scope of a timeline (<c>GET api/timeline</c>): a folder and below, or a search there.</summary>
public sealed record TimelineQuery(
    [FromQuery(Name = "q")] string? Q = null,
    [FromQuery(Name = "path")] string? Path = null
);

/// <summary>
/// The word typed (<c>GET api/search/suggest</c>) or the search counted (<c>GET api/search/facets</c>), in a folder.
/// </summary>
public sealed record SearchAidQuery(
    [FromQuery(Name = "q")] string? Q = null,
    [FromQuery(Name = "path")] string? Path = null
);

/// <summary>The day of "on this day" (<c>GET api/timeline/on-this-day</c>), <c>yyyy-MM-dd</c>.</summary>
public sealed record OnThisDayQuery([FromQuery(Name = "date")] string? Date = null);
