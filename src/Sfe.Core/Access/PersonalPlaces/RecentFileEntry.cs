namespace Otools.Net.Sfe.Core.Access.PersonalPlaces;

/// <param name="Path">Relative to the library root ('/' separated).</param>
/// <param name="OpenedAt">When the account last opened it (UTC).</param>
public sealed record RecentFileEntry(string Path, DateTime OpenedAt);
