namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// A public share (agents/docs/features/public-shares.md): a link an account gives out so that someone without an
/// account sees a file, a folder or a chosen set of items, with options. Its token is a random lookup and secret
/// (<see cref="Access.Sharing.PublicShareToken"/>); only the secret's hash is kept, with a copy protected by the
/// server's keys so that the owner can copy the link again. Targets are kept by path: renames made in SFE follow them,
/// a target deleted ends the share. Removed with its account and its space; ended rows are swept after a while.
/// </summary>
public sealed class PublicShare
{
    /// <summary>Length of <see cref="Lookup"/> (8 random bytes in base64url).</summary>
    public const int LookupLength = 11;

    /// <summary>Length of <see cref="SecretHash"/> (SHA-256).</summary>
    public const int HashLength = 32;

    /// <summary>Longest <see cref="Label"/>.</summary>
    public const int MaxLabelLength = 200;

    /// <summary>The share's id: never in a link given out (it would tell how many exist).</summary>
    public long Id { get; set; }

    /// <summary>The space the target is in.</summary>
    public int TenantId { get; set; }

    /// <summary>The account that made it: guests see what it may see, now.</summary>
    public int UserId { get; set; }

    /// <summary>What is shared: a file, a folder, or items (<see cref="PublicShareItem"/>).</summary>
    public PublicShareKind Kind { get; set; }

    /// <summary>The file or folder shared, relative to the library root, '/' separated; null for items.</summary>
    public string? Path { get; set; }

    /// <summary>
    /// A link to a collection (<see cref="PublicShareKind.Collection"/>): the collection's id in the space's index;
    /// null for other links. Not a foreign key: collections live in each space's own database.
    /// </summary>
    public int? CollectionId { get; set; }

    /// <summary>The title guests see; the target's name when null.</summary>
    public string? Label { get; set; }

    /// <summary>The public part of the token that finds the row (random, unique); never enough to open it.</summary>
    public string Lookup { get; set; } = string.Empty;

    /// <summary>SHA-256 of the token's secret.</summary>
    public byte[] SecretHash { get; set; } = [];

    /// <summary>
    /// The secret under the server's Data Protection keys, so the owner can copy the link again; null once those keys
    /// are lost (the owner then gives the share a new address).
    /// </summary>
    public string? SecretProtected { get; set; }

    /// <summary>The password guests type, hashed as the accounts' (PBKDF2); null: no password.</summary>
    public string? PasswordHash { get; set; }

    /// <summary>
    /// Changed by a new password, a new address and the end of the share: every guest's pass made before stops.
    /// </summary>
    public int PassStamp { get; set; }

    /// <summary>Guests may download the files (else they only view them).</summary>
    public bool AllowDownload { get; set; }

    /// <summary>Guests of a folder may open its sub-folders.</summary>
    public bool ShowSubfolders { get; set; }

    /// <summary>The downloads allowed; null: no limit.</summary>
    public int? DownloadLimit { get; set; }

    /// <summary>The downloads made so far.</summary>
    public int DownloadCount { get; set; }

    /// <summary>The times guests opened it.</summary>
    public int OpenCount { get; set; }

    /// <summary>When a guest opened it last; null: never.</summary>
    public DateTime? LastOpened { get; set; }

    /// <summary>
    /// A drop link (<see cref="PublicShareKind.Drop"/>): the most bytes guests may send through it in all, files
    /// being sent counted at their full size; null for other links. Nullable as every column added to the table
    /// (SQLite adds only those).
    /// </summary>
    public long? DropLimit { get; set; }

    /// <summary>A drop link: the largest file a guest may send; null: no limit but <see cref="DropLimit"/>.</summary>
    public long? DropFileLimit { get; set; }

    /// <summary>A drop link: the bytes of the files guests sent (finished); null: none yet.</summary>
    public long? DroppedBytes { get; set; }

    /// <summary>A drop link: the files guests sent (finished); null: none yet.</summary>
    public int? DroppedFiles { get; set; }

    /// <summary>
    /// A drop link: how many of <see cref="DroppedFiles"/> its owner was told of (the notification of the next
    /// files names the rest); null: none.
    /// </summary>
    public int? DropsTold { get; set; }

    /// <summary>A drop link: when a guest's file last arrived (UTC); null: never.</summary>
    public DateTime? LastDropped { get; set; }

    /// <summary>When it was made (UTC).</summary>
    public DateTime Created { get; set; }

    /// <summary>When it stops working (UTC); null: never.</summary>
    public DateTime? Expires { get; set; }

    /// <summary>When it was ended (UTC); null while it works.</summary>
    public DateTime? Ended { get; set; }

    /// <summary>Why it ended; null while it works.</summary>
    public PublicShareEndReason? EndReason { get; set; }
}
