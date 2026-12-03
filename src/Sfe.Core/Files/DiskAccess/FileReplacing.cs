namespace Otools.Net.Sfe.Core.Files.DiskAccess;

/// <summary>
/// Puts a file written next to its target in the target's place, so a crash never leaves a half-written file. On
/// Windows another program (a virus scanner, the search indexer, a backup tool) can hold the target for a moment
/// after SFE wrote it: the move is then tried again a few times, for about 1.5 s in all, before its error is thrown.
/// </summary>
public static class FileReplacing
{
    private static readonly TimeSpan[] Waits =
    [
        TimeSpan.FromMilliseconds(50),
        TimeSpan.FromMilliseconds(100),
        TimeSpan.FromMilliseconds(200),
        TimeSpan.FromMilliseconds(400),
        TimeSpan.FromMilliseconds(800),
    ];

    /// <summary>Moves <paramref name="temporary"/> over <paramref name="target"/>, waiting while it is held.</summary>
    public static void Move(string temporary, string target)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                File.Move(temporary, target, overwrite: true);
                return;
            }
            catch (Exception ex) when (attempt < Waits.Length && MayPass(ex))
            {
                Thread.Sleep(Waits[attempt]);
            }
        }
    }

    /// <summary>As <see cref="Move"/>, waiting without holding a thread.</summary>
    public static async Task MoveAsync(string temporary, string target, CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                File.Move(temporary, target, overwrite: true);
                return;
            }
            catch (Exception ex) when (attempt < Waits.Length && MayPass(ex))
            {
                await Task.Delay(Waits[attempt], cancellationToken);
            }
        }
    }

    /// <summary>
    /// Whether the error can be another program holding the file; a missing file or folder stays missing.
    /// </summary>
    private static bool MayPass(Exception ex) =>
        ex is UnauthorizedAccessException
        || ex is IOException and not FileNotFoundException and not DirectoryNotFoundException;
}
