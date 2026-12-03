using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Sync.Jobs;

/// <summary>A sync job's words checked (<see cref="SyncJobStore"/>), then written to its row.</summary>
internal static class SyncJobChecks
{
    /// <summary>The errors of <paramref name="input"/> by field; null when it is fine.</summary>
    public static Dictionary<string, string[]>? Check(SyncJobInput input)
    {
        if (input.Name?.Trim() is not { Length: > 0 and <= SyncModel.MaxNameLength })
            return Error("name", $"Name the job (at most {SyncModel.MaxNameLength} characters).");
        if (input.Source is null || SyncJobStore.Normalize(input.Source) is null)
            return Error("source.path", "Name the folder to copy, inside its place.");
        if (input.Target is null || SyncJobStore.Normalize(input.Target) is null)
            return Error("target.path", "Name the folder to copy into, inside its place.");
        if (!Enum.IsDefined(input.Mode))
            return Error("mode", "Choose to copy the changes or to mirror the folder.");
        if (Nested(input.Source, input.Target))
            return Error("target.path", "The two folders must not be one inside the other.");
        if (SyncExclusions.Problem(input.Exclusions) is { } patterns)
            return Error("exclusions", patterns);
        if (SyncExclusions.Join(input.Exclusions)?.Length > SyncModel.MaxExclusionsLength)
            return Error("exclusions", $"The patterns take at most {SyncModel.MaxExclusionsLength} characters.");
        if (input.DeleteLimitPercent is < 1 or > 100)
            return Error("deleteLimitPercent", "The share of the target a run may delete is from 1 to 100 %.");
        if (input.DeleteLimitCount is < 0)
            return Error("deleteLimitCount", "The number of files a run may delete can't be below 0.");
        return null;
    }

    public static Dictionary<string, string[]> Error(string field, string message) => new() { [field] = [message] };

    /// <summary>A checked job written to its row.</summary>
    public static void Fill(SyncJob job, SyncJobInput input, DateTime now)
    {
        job.Name = input.Name!.Trim();
        job.SourceConnectionId = input.Source!.Connection;
        job.SourcePath = SyncJobStore.Normalize(input.Source)!;
        job.TargetConnectionId = input.Target!.Connection;
        job.TargetPath = SyncJobStore.Normalize(input.Target)!;
        job.Mode = input.Mode;
        job.ForGoodAllowed = input.ForGoodAllowed;
        job.Exclusions = SyncExclusions.Join(input.Exclusions);
        job.DeleteLimitPercent = input.DeleteLimitPercent;
        job.DeleteLimitCount = input.DeleteLimitCount;
        job.Updated = now;
    }

    /// <summary>The job's places, compared to see whether they changed.</summary>
    public static (int?, string, int?, string) Places(SyncJob job) =>
        (job.SourceConnectionId, job.SourcePath, job.TargetConnectionId, job.TargetPath);

    /// <summary>The same place, one folder the other or inside it (a run would copy into what it reads).</summary>
    private static bool Nested(SyncPlace source, SyncPlace target)
    {
        if (source.Connection != target.Connection)
            return false;
        var (from, to) = (SyncJobStore.Normalize(source)!, SyncJobStore.Normalize(target)!);
        return Within(from, to) || Within(to, from);
    }

    /// <summary>
    /// <paramref name="path"/> is <paramref name="folder"/> or below it, ignoring case (whatever the place's rule).
    /// </summary>
    private static bool Within(string path, string folder) =>
        folder.Length == 0
        || string.Equals(path, folder, StringComparison.OrdinalIgnoreCase)
        || path.StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase);
}
