using Otools.Net.Sfe.Core.Sync.Deletes;

namespace Otools.Net.Sfe.Core.Sync.Runs;

/// <summary>What a mirror run saw of both sides, for its guards (<see cref="SyncGuards"/>).</summary>
/// <param name="SourceFiles">Files of the source walked (left-out ones not counted).</param>
/// <param name="TargetFiles">Files of the target seen: in the folders walked and in those to delete.</param>
/// <param name="ToDelete">Files the source no longer has, to delete at the target.</param>
/// <param name="SourceIncomplete">A folder of the source could not be listed.</param>
public sealed record SyncTally(long SourceFiles, long TargetFiles, long ToDelete, bool SourceIncomplete);
