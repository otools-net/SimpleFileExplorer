using Microsoft.AspNetCore.Mvc;

namespace Otools.Net.Sfe.Api.Endpoints.Viewers;

/// <summary>The query of <c>GET api/streaming/play</c>.</summary>
/// <param name="Path">The video, relative to the library root.</param>
/// <param name="T">Seconds from the start of the video.</param>
/// <param name="Id">Names the player asking: its next request stops this stream.</param>
/// <param name="Audio">The sound track to play, counted among the video's sound tracks from 0
/// (<c>videos/tracks</c>); the first when missing or not one of them.</param>
internal sealed record StreamPlayQuery(
    [property: FromQuery(Name = "path")] string Path,
    [property: FromQuery(Name = "t")] double T = 0,
    [property: FromQuery(Name = "id")] string? Id = null,
    [property: FromQuery(Name = "audio")] int Audio = 0
);
