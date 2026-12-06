using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// The paths locks are kept by: the names below the space's top joined with <c>/</c>, compared as the server's file
/// system compares names (case ignored on Windows).
/// </summary>
public static class DavLockPaths
{
    /// <summary>How two paths are compared.</summary>
    public static StringComparer Comparer => LibraryPaths.PathComparer;

    /// <summary>The path of <paramref name="segments"/>.</summary>
    public static string Of(IEnumerable<string> segments) => string.Join('/', segments);

    /// <summary><paramref name="path"/> is somewhere below <paramref name="folder"/> (not the folder itself).</summary>
    public static bool IsBelow(string path, string folder)
    {
        if (folder.Length == 0)
            return path.Length > 0;
        return path.Length > folder.Length + 1
            && path[folder.Length] == '/'
            && Comparer.Equals(path[..folder.Length], folder);
    }

    /// <summary>The folders above <paramref name="path"/>, from its own folder up to the space's top.</summary>
    public static IEnumerable<string> Above(string path)
    {
        for (var slash = path.LastIndexOf('/'); slash > 0; slash = path.LastIndexOf('/', slash - 1))
            yield return path[..slash];
        if (path.Length > 0)
            yield return "";
    }

    /// <summary>The folder holding <paramref name="path"/> (the space's top: empty).</summary>
    public static string Parent(string path)
    {
        var slash = path.LastIndexOf('/');
        return slash < 0 ? "" : path[..slash];
    }
}
