using Otools.Net.Sfe.Core.Files.DiskAccess;
using Otools.Net.Sfe.Core.Files.Jobs;

namespace Otools.Net.Sfe.Core.Files;

/// <summary>Sizes and parts of paths the library's file jobs share (<see cref="FileJobs"/>).</summary>
internal static class JobPaths
{
    /// <summary>Bytes written between two reads of the free space while extracting or compressing.</summary>
    public const long FreeSpaceStep = 64L << 20;

    /// <summary>The server's free space margin, in bytes.</summary>
    public static long Margin(Options.SfeOptions settings) =>
        Math.Max(0, settings.Files.MinimumFreeSpaceMegabytes) * 1024L * 1024;

    /// <summary>Bytes of a file, or of the files below a folder (links not followed).</summary>
    public static long SizeOf(string full)
    {
        try
        {
            return File.Exists(full)
                ? new FileInfo(full).Length
                : FileTree.Files(full).Sum(f => new FileInfo(f).Length);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }

    /// <summary>The folder holding a library path ("" at the root).</summary>
    public static string Parent(string path) =>
        path.LastIndexOf('/') is var slash and >= 0 ? path[..slash] : string.Empty;

    /// <summary>The last name of a library path.</summary>
    public static string Base(string path) => path.Split('/')[^1];
}
