using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Notes;

/// <summary>
/// Writes the <see cref="FileNote"/> rows: a change, and a description given back to a file (a relink, a restore, the
/// kept copy of a duplicate), which never replaces the one the file has.
/// </summary>
internal static class FileNoteRows
{
    /// <summary>Writes the description of the file <paramref name="fileId"/>; null takes it away.</summary>
    public static async Task WriteAsync(
        SfeDbContext db,
        int fileId,
        FileNoteRecord? note,
        CancellationToken cancellationToken
    )
    {
        if (note is null)
        {
            await db.FileNotes.Where(n => n.FileId == fileId).ExecuteDeleteAsync(cancellationToken);
            return;
        }

        var row = await db.FileNotes.FirstOrDefaultAsync(n => n.FileId == fileId, cancellationToken);
        if (row is null)
        {
            row = new FileNote { FileId = fileId };
            db.FileNotes.Add(row);
        }

        row.Text = note.Text;
        row.AuthorId = note.AuthorId;
        row.UpdatedAt = note.UpdatedAt;
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Gives the file <paramref name="fileId"/> the description <paramref name="note"/> unless it has one already
    /// (someone wrote it meanwhile: a choice made on that file, kept).
    /// </summary>
    public static async Task GiveAsync(
        SfeDbContext db,
        int fileId,
        FileNoteRecord? note,
        CancellationToken cancellationToken
    )
    {
        if (note is null || await db.FileNotes.AnyAsync(n => n.FileId == fileId, cancellationToken))
            return;
        db.FileNotes.Add(
            new FileNote
            {
                FileId = fileId,
                Text = note.Text,
                AuthorId = note.AuthorId,
                UpdatedAt = note.UpdatedAt,
            }
        );
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>The description of the missing file <paramref name="missingId"/>, given to a relinked file.</summary>
    public static async Task GiveFromMissingAsync(
        SfeDbContext db,
        int missingId,
        int fileId,
        CancellationToken cancellationToken
    )
    {
        var note = await db
            .MissingFileNotes.Where(n => n.MissingFileId == missingId)
            .Select(n => new FileNoteRecord(n.Text, n.AuthorId, n.UpdatedAt))
            .FirstOrDefaultAsync(cancellationToken);
        await GiveAsync(db, fileId, note, cancellationToken);
    }

    /// <summary>
    /// The description of the file <paramref name="fromId"/>, given to the file <paramref name="fileId"/> (the copy kept
    /// of a duplicate).
    /// </summary>
    public static async Task GiveFromFileAsync(
        SfeDbContext db,
        int fromId,
        int fileId,
        CancellationToken cancellationToken
    )
    {
        var note = await db
            .FileNotes.Where(n => n.FileId == fromId)
            .Select(n => new FileNoteRecord(n.Text, n.AuthorId, n.UpdatedAt))
            .FirstOrDefaultAsync(cancellationToken);
        await GiveAsync(db, fileId, note, cancellationToken);
    }
}
