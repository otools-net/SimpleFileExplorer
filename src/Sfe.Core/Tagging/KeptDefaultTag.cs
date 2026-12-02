using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Tagging;

/// <summary>A default tag of a folder taken with it to the trash (<see cref="TrashEntry.DefaultTags"/>).</summary>
/// <param name="Path">The folder it is set on, relative to the folder deleted (empty: that folder itself).</param>
/// <param name="TagId">The tag.</param>
/// <param name="Created">When it was set on the folder.</param>
public sealed record KeptDefaultTag(string Path, int TagId, DateTime Created);
