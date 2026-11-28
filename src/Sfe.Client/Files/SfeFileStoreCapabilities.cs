namespace Otools.Net.Sfe.Client;

/// <summary>
/// What an <see cref="ISfeFileStore"/> can do: a call needing what it lacks fails with
/// <see cref="SfeNotSupportedException"/> before being sent, and a choice it doesn't have is told here.
/// </summary>
public sealed class SfeFileStoreCapabilities
{
    /// <summary>The library's: every call, SFE's trash, clashes asked, folders merged.</summary>
    internal static SfeFileStoreCapabilities Library { get; } =
        new()
        {
            RangedReads = true,
            Uploads = true,
            Moves = true,
            Copies = true,
            ConflictQuestions = true,
            FolderMerge = true,
            CopiesKeepTags = true,
            Trash = true,
        };

    /// <summary>A part of a file can be read; without it a file is always read whole, from its start.</summary>
    public bool RangedReads { get; init; }

    /// <summary>Files can be uploaded.</summary>
    public bool Uploads { get; init; }

    /// <summary>The largest part of an upload, in bytes; null when the store sets no limit.</summary>
    public long? MaxUploadPart { get; init; }

    /// <summary>Items can be moved inside the store.</summary>
    public bool Moves { get; init; }

    /// <summary>Items can be copied inside the store.</summary>
    public bool Copies { get; init; }

    /// <summary>
    /// A move's or copy's clash with <see cref="SfeConflictChoice.Ask"/> makes the job wait for an answer
    /// (<see cref="SfeJobWaitOptions.OnConflict"/>); without it the item is left, its result
    /// <see cref="SfeItemStatus.Exists"/>.
    /// </summary>
    public bool ConflictQuestions { get; init; }

    /// <summary>
    /// <see cref="SfeConflictChoice.Merge"/> puts a folder's items into the folder of its name; without it Merge
    /// leaves the item as Ask does.
    /// </summary>
    public bool FolderMerge { get; init; }

    /// <summary>Copies get their originals' tags when <see cref="SfeJobOptions.KeepTags"/> asks it.</summary>
    public bool CopiesKeepTags { get; init; }

    /// <summary>
    /// Deletes go to SFE's trash when it is on (<see cref="SfeDeleteResult.TrashId"/>, <see cref="SfeClient.Trash"/>).
    /// </summary>
    public bool Trash { get; init; }

    /// <summary>Deletes go to the provider's own trash (undone there, not in SFE).</summary>
    public bool OwnTrash { get; init; }

    /// <summary>The name of the content hash it gives (<c>dropbox</c>, <c>sha256</c>…); null for none.</summary>
    public string? ContentHash { get; init; }

    /// <summary>A connection's capabilities, as the store's.</summary>
    internal static SfeFileStoreCapabilities Of(SfeConnectionCapabilities connection) =>
        new()
        {
            RangedReads = connection.RangedReads,
            Uploads = connection.UploadsInParts,
            MaxUploadPart = connection.MaxUploadPart,
            Moves = connection.ServerSideMove,
            Copies = connection.ServerSideCopy,
            OwnTrash = connection.OwnTrash,
            ContentHash = connection.ContentHash,
        };
}
