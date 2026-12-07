using Microsoft.EntityFrameworkCore;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>The moments marked in videos (see <see cref="SfeDbContext"/> and <see cref="VideoMarkerModel"/>).</summary>
public partial class SfeDbContext
{
    /// <summary>The moments marked in videos: each account's own, and those shared with everyone.</summary>
    public DbSet<VideoMarker> VideoMarkers => Set<VideoMarker>();
}
