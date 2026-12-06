namespace Otools.Net.Sfe.Core.Files.StreamedWrites;

/// <summary>How a file written from a stream (<see cref="StreamedFiles"/>) went, at each of its steps.</summary>
public enum StreamedStatus
{
    /// <summary>The step was done (begun, written; placed as a new file).</summary>
    Done,

    /// <summary>Placed over the file of that name, which kept its index row.</summary>
    Replaced,

    /// <summary>The folder it goes into is not there.</summary>
    NotFound,

    /// <summary>The name can't be used (refused by the system or SFE, or too long for the index).</summary>
    Invalid,

    /// <summary>A folder has that name.</summary>
    IsFolder,

    /// <summary>A file of that name came meanwhile, and the writer may not replace it.</summary>
    Exists,

    /// <summary>The file there is a link, or marked read-only: it is not written over.</summary>
    Unwritable,

    /// <summary>Larger than a file may be here (<c>Files:Uploads:MaxFileSizeMegabytes</c>).</summary>
    TooLarge,

    /// <summary>The volume would keep less free space than <c>Files:MinimumFreeSpaceMegabytes</c>.</summary>
    NoRoom,

    /// <summary>A scan runs over the folder: try again once it has finished.</summary>
    ScanRunning,

    /// <summary>The disk refused.</summary>
    Failed,
}
