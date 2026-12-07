namespace Otools.Net.Sfe.Core.Data;

/// <summary>What a public share gives (stored by name).</summary>
public enum PublicShareKind
{
    /// <summary>One file.</summary>
    File,

    /// <summary>One folder, with its sub-folders when the share shows them.</summary>
    Folder,

    /// <summary>Files and folders chosen one by one, or the results of a search when the share was made.</summary>
    Items,

    /// <summary>
    /// A folder that guests only send files into (A2, "file drop"): they never see what it holds. Its limits and counts
    /// are the <c>Drop…</c> columns of <see cref="PublicShare"/>.
    /// </summary>
    Drop,

    /// <summary>
    /// A collection of the space (A3.3, agents/docs/features/collections.md): its files in its order, read from the
    /// collection at each request (<see cref="PublicShare.CollectionId"/>), as its owner may see them then.
    /// </summary>
    Collection,
}
