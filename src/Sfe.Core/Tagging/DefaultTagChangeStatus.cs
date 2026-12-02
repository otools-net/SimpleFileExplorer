namespace Otools.Net.Sfe.Core.Tagging;

/// <summary>How a change of a folder's default tags went (<see cref="FolderDefaultTags.ChangeAsync"/>).</summary>
public enum DefaultTagChangeStatus
{
    /// <summary>Done.</summary>
    Ok,

    /// <summary>A tag given does not exist (the error says which).</summary>
    Invalid,

    /// <summary>The folder is not a folder of the library.</summary>
    NotFound,
}
