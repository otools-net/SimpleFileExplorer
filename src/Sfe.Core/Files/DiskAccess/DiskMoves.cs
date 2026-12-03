using Otools.Net.Sfe.Core.Files.FileChanges;

namespace Otools.Net.Sfe.Core.Files.DiskAccess;

/// <summary>A file or folder moved on the disk, retried a few times while another program holds it.</summary>
internal static class DiskMoves
{
    /// <summary>
    /// Tries of a rename refused because a file is in use (a thumbnail being made...), and the wait between them.
    /// </summary>
    private const int InUseAttempts = 3;
    private static readonly TimeSpan InUseDelay = TimeSpan.FromMilliseconds(250);

    internal static async Task MoveAsync(
        string from,
        string to,
        bool isFolder,
        bool caseOnly,
        CancellationToken cancellationToken
    )
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                MoveOnce(from, to, isFolder, caseOnly);
                return;
            }
            catch (IOException ex) when (attempt < InUseAttempts && FileOperations.IsInUse(ex))
            {
                // A thumbnail or a fingerprint being made holds the file for a moment.
                await Task.Delay(InUseDelay, cancellationToken);
            }
        }
    }

    private static void MoveOnce(string from, string to, bool isFolder, bool caseOnly)
    {
        if (!caseOnly)
        {
            Move(from, to, isFolder);
            return;
        }

        // Some systems take a move to the same path (other case) as nothing to do: go through another name.
        var temporary = Path.Join(Path.GetDirectoryName(from)!, $".sfe-rename-{Guid.NewGuid():N}");
        Move(from, temporary, isFolder);
        try
        {
            Move(temporary, to, isFolder);
        }
        catch
        {
            Move(temporary, from, isFolder);
            throw;
        }
    }

    private static void Move(string source, string destination, bool isFolder)
    {
        if (isFolder)
            Directory.Move(source, destination);
        else
            File.Move(source, destination, overwrite: false);
    }
}
