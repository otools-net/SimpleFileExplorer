using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Marking;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Notes;

/// <summary>
/// The descriptions of the library's files (<see cref="FileNote"/>, agents/docs/features/descriptions.md): one per
/// file, shared by the space. A file not indexed yet is indexed (its folder only) first, as for ratings.
/// </summary>
public sealed class FileNoteService(IDbContextFactory<SfeDbContext> dbFactory, LibraryPaths paths, MarkTargets targets)
{
    /// <summary>
    /// The files among <paramref name="items"/> that have a description, marked so
    /// (<see cref="LibraryItem.Described"/>), read in one query; the others as they were.
    /// </summary>
    public async Task<IReadOnlyList<LibraryItem>> AttachAsync(
        IReadOnlyList<LibraryItem> items,
        CancellationToken cancellationToken = default
    )
    {
        var byFullName = new Dictionary<string, int>(LibraryPaths.PathComparer);
        for (var i = 0; i < items.Count; i++)
        {
            if (items[i].Kind != ItemKind.Directory && paths.TryResolve(items[i].Path, out var fullPath))
                byFullName[fullPath] = i;
        }
        if (byFullName.Count == 0)
            return items;

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var names = byFullName.Keys.ToList();
        var described = await db
            .FileNotes.Where(n => names.Contains(n.File!.FullName))
            .Select(n => n.File!.FullName)
            .ToListAsync(cancellationToken);
        if (described.Count == 0)
            return items;
        var result = items.ToList();
        foreach (var fullName in described)
        {
            if (byFullName.TryGetValue(fullName, out var index))
                result[index] = result[index] with { Described = true };
        }
        return result;
    }

    /// <summary>The description of the file at <paramref name="fullPath"/>; null when it has none.</summary>
    public async Task<FileNoteRecord?> GetAsync(string fullPath, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db
            .FileNotes.Where(n => n.File!.FullName == fullPath)
            .Select(n => new FileNoteRecord(n.Text, n.AuthorId, n.UpdatedAt))
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// Writes the description of the file at <paramref name="path"/> (relative to the library), or takes it away when
    /// <paramref name="text"/> holds nothing but spaces.
    /// </summary>
    public async Task<FileNoteResult> SetAsync(
        string path,
        string? text,
        int? authorId,
        CancellationToken cancellationToken = default
    )
    {
        var cleaned = Clean(text);
        if (cleaned.Length > FileNote.MaxTextLength)
        {
            return new FileNoteResult(
                null,
                null,
                MarkTargets.Error("text", $"A description holds at most {FileNote.MaxTextLength:N0} characters.")
            );
        }

        var (files, errors) = await targets.IndexAsync([path], cancellationToken, "So it can't have a description.");
        if (files is not [var (fullPath, fileId)])
            return new FileNoteResult(null, null, errors);

        // Whole milliseconds: PostgreSQL keeps microseconds, so the answer says what a later read gives.
        var now = DateTime.UtcNow;
        now = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMillisecond));
        var note = cleaned.Length == 0 ? null : new FileNoteRecord(cleaned, authorId, now);
        for (var attempt = 1; ; attempt++)
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            try
            {
                await FileNoteRows.WriteAsync(db, fileId, note, cancellationToken);
                return new FileNoteResult(fullPath, note);
            }
            catch (DbUpdateException) when (attempt < 3)
            {
                // Another request wrote the file's first description at the same time: read its row again.
            }
        }
    }

    /// <summary>
    /// The text as it is kept: line ends as <c>\n</c>, no blank lines nor spaces at the end, no blank lines at the
    /// start (the first line's spaces stay: they may start a block of code).
    /// </summary>
    internal static string Clean(string? text)
    {
        var lines = (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').TrimEnd();
        var start = 0;
        while (lines.IndexOf('\n', start) is var end and >= 0 && string.IsNullOrWhiteSpace(lines[start..end]))
            start = end + 1;
        return lines[start..];
    }
}
