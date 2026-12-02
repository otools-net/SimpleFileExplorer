namespace Otools.Net.Sfe.Core.Backup;

/// <summary>A backup written, ready to download.</summary>
/// <param name="Path">The zip file, in the temporary folder: whoever serves it deletes it.</param>
/// <param name="FileName">Name to download it as.</param>
/// <param name="Size">Its size in bytes.</param>
public sealed record BackupArchive(string Path, string FileName, long Size);
