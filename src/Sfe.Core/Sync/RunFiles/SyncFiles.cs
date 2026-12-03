using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Sync.Runs;

namespace Otools.Net.Sfe.Core.Sync.RunFiles;

/// <summary>
/// Where a library's sync jobs keep their files (<c>{Thumbnails:CacheDirectory}/sync/{job id}/</c>): the deletes a
/// mirror run found (for the run only), the last dry run's list and its end.
/// </summary>
public sealed class SyncFiles(IOptionsMonitor<SfeOptions> options)
{
    /// <summary>The folder of the sync jobs' files, in the server's cache folder.</summary>
    public const string FolderName = "sync";

    /// <summary>The folder of the job's files.</summary>
    public string Folder(int jobId) =>
        Path.Combine(options.CurrentValue.Thumbnails.CacheDirectory, FolderName, jobId.ToString());

    /// <summary>The items a mirror run deletes once its walk ended.</summary>
    public string Deletes(int jobId) => Path.Combine(Folder(jobId), "deletes.jsonl");

    /// <summary>The last dry run's list (<see cref="SyncListItem"/>, one per line).</summary>
    public string DryRunList(int jobId) => Path.Combine(Folder(jobId), "dry-run.jsonl");

    /// <summary>How the last dry run ended (<see cref="SyncDryRunEnd"/>); missing while it runs.</summary>
    public string DryRunEnd(int jobId) => Path.Combine(Folder(jobId), "dry-run.json");

    /// <summary>A dry run's list and end gone (the job changed).</summary>
    public void ForgetDryRun(int jobId)
    {
        Delete(DryRunEnd(jobId));
        Delete(DryRunList(jobId));
    }

    /// <summary>All the job's files gone (the job deleted).</summary>
    public void Forget(int jobId)
    {
        try
        {
            if (Directory.Exists(Folder(jobId)))
                Directory.Delete(Folder(jobId), recursive: true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    internal static void Delete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
