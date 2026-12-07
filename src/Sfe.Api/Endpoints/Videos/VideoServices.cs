using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Videos;

namespace Otools.Net.Sfe.Api.Endpoints.Videos;

/// <summary>
/// What the routes of a video's tracks take from the container (bound with <c>[AsParameters]</c>; none of it is in
/// the OpenAPI document).
/// </summary>
internal sealed record VideoServices(
    VideoTrackReader Tracks,
    SubtitleExtractor Subtitles,
    LibraryPaths Paths,
    CurrentAccess Current
);
