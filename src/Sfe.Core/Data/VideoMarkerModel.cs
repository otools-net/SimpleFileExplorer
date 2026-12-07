using Microsoft.EntityFrameworkCore;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// The table of the moments marked in videos (<see cref="VideoMarker"/>, agents/docs/features/video-markers.md). New
/// in 2.1: an existing SQLite index gets it from <see cref="DatabaseSchema"/>.
/// </summary>
internal static class VideoMarkerModel
{
    public static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<VideoMarker>(entity =>
        {
            entity.ToTable("VideoMarkers");
            // A video's markers: the shared ones and those of the account asking.
            entity.HasIndex(m => new { m.FileId, m.UserId });
            // An account's markers, for when the account goes.
            entity.HasIndex(m => m.UserId);
            entity.Property(m => m.Label).HasMaxLength(VideoMarker.MaxLabelLength);
            entity.HasOne(m => m.File).WithMany().HasForeignKey(m => m.FileId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
