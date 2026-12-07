namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// A file's description (agents/docs/features/descriptions.md): Markdown text that the space shares, one per file. Kept
/// on the index's row, so it follows the file through renames and moves.
/// </summary>
public sealed class FileNote
{
    /// <summary>The most characters a <see cref="Text"/> may have.</summary>
    public const int MaxTextLength = 10_000;

    /// <summary>The file: the index's row, which renames and moves keep.</summary>
    public int FileId { get; set; }

    /// <summary>The file.</summary>
    public FileEntry? File { get; set; }

    /// <summary>The description, in Markdown.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>
    /// The account that wrote it last (an id of the accounts' database: no foreign key); null when the server's own
    /// administrator without an account did.
    /// </summary>
    public int? AuthorId { get; set; }

    /// <summary>When it was written last (UTC).</summary>
    public DateTime UpdatedAt { get; set; }
}
