using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.Jobs;

namespace Otools.Net.Sfe.Api.Endpoints.FileManagement;

/// <param name="Path">The folder to create the new one in (root-relative; empty for the root).</param>
/// <param name="Name">The new folder's name.</param>
public sealed record CreateFolderRequest(string? Path, string? Name);

/// <summary>An empty file to create.</summary>
/// <param name="Path">The folder to create it in (root-relative; empty for the root).</param>
/// <param name="Name">The new file's name, with its extension.</param>
public sealed record CreateFileRequest(string? Path, string? Name);

/// <param name="Path">The file or folder to rename (root-relative).</param>
/// <param name="Name">Its new name, in the same folder.</param>
public sealed record RenameRequest(string? Path, string? Name);

/// <param name="Paths">The files and folders to delete (root-relative).</param>
/// <param name="Permanent">Skip the trash (always, when <c>Files:DeletePermanently</c> is on).</param>
public sealed record DeleteRequest(IReadOnlyList<string>? Paths, bool Permanent = false);

/// <summary>What became of one item of a delete.</summary>
/// <param name="Path">The item (root-relative).</param>
/// <param name="Status">Done, or why not.</param>
/// <param name="Message">Why it was not deleted, for the person.</param>
/// <param name="TrashId">Its entry in the trash, for an Undo; null when deleted for good or not deleted.</param>
public sealed record DeletedItem(string Path, FileOperationStatus Status, string? Message = null, int? TrashId = null);

/// <summary>What a delete did, item by item.</summary>
/// <param name="Items">Each item asked, in order.</param>
/// <param name="Permanent">The items were deleted for good, not moved to the trash.</param>
public sealed record DeleteResults(IReadOnlyList<DeletedItem> Items, bool Permanent);

/// <summary>What emptying the trash did.</summary>
/// <param name="Purged">Entries deleted for good.</param>
public sealed record EmptiedTrash(int Purged);

/// <param name="Paths">What would move.</param>
/// <param name="Target">The folder it would go into.</param>
public sealed record MoveCheckRequest(IReadOnlyList<string>? Paths, string? Target);

/// <summary>
/// Someone who would see or change more of a moved folder than before (its new parent gives more access).
/// </summary>
/// <param name="Folder">The moved folder (root-relative, where it is now).</param>
/// <param name="Who">The group's or account's name ("Visitors" for the Guests group).</param>
/// <param name="IsGroup">A group, not an account.</param>
/// <param name="Before">What it may do there now.</param>
/// <param name="After">What it could do there after the move.</param>
public sealed record AccessGain(string Folder, string Who, bool IsGroup, FolderLevel Before, FolderLevel After);

/// <summary>What a move would change in who sees what.</summary>
/// <param name="Gains">Those who would see or change more; empty when nobody.</param>
public sealed record MoveCheck(IReadOnlyList<AccessGain> Gains);

/// <summary>The person's answer to a job's question about a name already taken.</summary>
/// <param name="Choice">Replace, skip or keep both.</param>
/// <param name="ForAll">The same answer for the job's other items whose name is taken.</param>
public sealed record JobAnswer(ConflictChoice Choice, bool ForAll = false);

/// <param name="Paths">Files and folders to compress (root-relative).</param>
/// <param name="Target">The folder the zip goes into.</param>
/// <param name="Name">The zip's name (<c>.zip</c> added); null: its only item's, else their folder's.</param>
/// <param name="Level">0 (stored) to 9 (smallest, slowest); 6 by default.</param>
/// <param name="SkipCompressed">Pictures, videos, archives… stored whatever the level.</param>
/// <param name="Password">Encrypts the files with AES-256 (the names stay readable); held by the job only while it
/// runs.</param>
/// <param name="Conflicts">What to do when a zip of that name is there already.</param>
public sealed record CompressRequest(
    IReadOnlyList<string>? Paths,
    string? Target,
    string? Name = null,
    int Level = 6,
    bool SkipCompressed = true,
    string? Password = null,
    ConflictChoice Conflicts = ConflictChoice.Ask
);
