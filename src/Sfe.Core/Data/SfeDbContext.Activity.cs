using Microsoft.EntityFrameworkCore;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>The space's activity (see <see cref="SfeDbContext"/> and <see cref="ActivityModel"/>).</summary>
public partial class SfeDbContext
{
    /// <summary>The space's activity: what was added, moved, renamed, deleted and tagged, grouped.</summary>
    public DbSet<ActivityEntry> ActivityEntries => Set<ActivityEntry>();
}
