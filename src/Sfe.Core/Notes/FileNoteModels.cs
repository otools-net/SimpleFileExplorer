namespace Otools.Net.Sfe.Core.Notes;

/// <summary>A file's description as it is kept (agents/docs/features/descriptions.md).</summary>
/// <param name="Text">The description, in Markdown.</param>
/// <param name="AuthorId">The account that wrote it last; null when unknown.</param>
/// <param name="UpdatedAt">When it was written last (UTC).</param>
public sealed record FileNoteRecord(string Text, int? AuthorId, DateTime UpdatedAt);

/// <summary>What a change of a description did, or why it did nothing.</summary>
/// <param name="FullPath">The file; null when refused.</param>
/// <param name="Note">The description after the change; null when it was taken away (or refused).</param>
/// <param name="Errors">Why it was refused, by field; null when done.</param>
public sealed record FileNoteResult(
    string? FullPath,
    FileNoteRecord? Note,
    IReadOnlyDictionary<string, string[]>? Errors = null
);
