using Otools.Net.Sfe.Core.Access;

namespace Otools.Net.Sfe.Core.Notes;

/// <summary>
/// Turns kept descriptions into <see cref="FileNoteView"/>s: the author's id becomes the name that the accounts'
/// database shows today (renamed accounts show their new name; deleted ones none). Visitors without an account are
/// told no name: the names of the space's accounts are for its members.
/// </summary>
public sealed class FileNoteViews(FileNoteService notes, AccessService accounts)
{
    /// <summary>
    /// The description of the file at <paramref name="fullPath"/> (<paramref name="path"/> in the library); null when
    /// it has none.
    /// </summary>
    public async Task<FileNoteView?> FindAsync(
        string fullPath,
        string path,
        bool withAuthor,
        CancellationToken cancellationToken
    )
    {
        var note = await notes.GetAsync(fullPath, cancellationToken);
        return note is null ? null : await ViewAsync(path, note, withAuthor, cancellationToken);
    }

    /// <summary>
    /// The view of <paramref name="note"/>, the description of the file at <paramref name="path"/>; a view without
    /// text when it is null. <paramref name="withAuthor"/>: the author's name is told (to an account, not a visitor).
    /// </summary>
    public async Task<FileNoteView> ViewAsync(
        string path,
        FileNoteRecord? note,
        bool withAuthor,
        CancellationToken cancellationToken
    )
    {
        if (note is null)
            return new FileNoteView(path, null, null, null);
        string? author = null;
        if (withAuthor && note.AuthorId is { } authorId)
            (await accounts.ShownNamesAsync([authorId], cancellationToken)).TryGetValue(authorId, out author);
        var updated = new DateTimeOffset(DateTime.SpecifyKind(note.UpdatedAt, DateTimeKind.Utc));
        return new FileNoteView(path, note.Text, author, updated);
    }
}
