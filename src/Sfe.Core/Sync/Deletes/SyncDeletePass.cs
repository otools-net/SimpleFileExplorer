using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Sync.RunFiles;
using Otools.Net.Sfe.Core.Sync.Runs;

namespace Otools.Net.Sfe.Core.Sync.Deletes;

/// <summary>
/// The deletes of a mirror run, once its walk ended and its guards let them go ahead
/// (agents/docs/features/sync-jobs.md): read back from the file the walk wrote, one at a time; each item looked at
/// again (gone, or a file now a folder: left), then deleted to the target's trash, and the job's records under it
/// forgotten.
/// </summary>
internal sealed class SyncDeletePass(SyncStart start, SyncRecords records, SyncProgress progress, ILogger logger)
{
    public async Task RunAsync(string file, CancellationToken cancellationToken)
    {
        await foreach (var deletion in SyncLines.ReadAsync<SyncDeletion>(file, cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress.Folder = deletion.Path;
            try
            {
                await DeleteAsync(deletion, cancellationToken);
            }
            catch (RemoteStorageException failure) when (failure.Kind != RemoteErrorKind.CredentialsEnded)
            {
                progress.Fail(deletion.Path, failure.Message);
                logger.LogWarning("{Path} was not deleted: {Problem}", deletion.Path, failure.Message);
            }
        }
    }

    private async Task DeleteAsync(SyncDeletion deletion, CancellationToken cancellationToken)
    {
        if (
            await start.Target.GetAsync(deletion.At, cancellationToken) is not { } item
            || item.IsFolder != deletion.Folder
        )
        {
            return;
        }

        await start.Target.DeleteAsync(item, cancellationToken);
        if (deletion.Folder)
            await records.ForgetFolderAsync(start.Job.Id, deletion.Path, cancellationToken);
        progress.Deleted(deletion.Files);
        logger.LogInformation(
            "Deleted {Path}{Files} (not at the source any more)",
            deletion.Path,
            deletion.Folder ? $" and its {deletion.Files:N0} files" : ""
        );
    }
}
