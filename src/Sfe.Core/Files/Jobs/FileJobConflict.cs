namespace Otools.Net.Sfe.Core.Files.Jobs;

/// <param name="Source">What is moved or copied.</param>
/// <param name="Existing">What is already there under that name.</param>
/// <param name="CanReplace">The person may replace it (it would go to the trash).</param>
/// <param name="CanMerge">Both are folders and the job may merge them (<see cref="ConflictChoice.Merge"/>).</param>
public sealed record FileJobConflict(ClashSide Source, ClashSide Existing, bool CanReplace, bool CanMerge = false);
