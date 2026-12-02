namespace Otools.Net.Sfe.Core.Data;

/// <summary>What a trash entry is when it isn't something deleted.</summary>
public enum TrashEntryKind
{
    /// <summary>A file's content before an editor saved over it (agents/docs/features/text-editor.md).</summary>
    PreviousVersion,
}
