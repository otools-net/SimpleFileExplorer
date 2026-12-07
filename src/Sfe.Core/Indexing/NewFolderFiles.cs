namespace Otools.Net.Sfe.Core.Indexing;

/// <summary>The files a scan found new in one folder (<see cref="NewFiles.Folders"/>).</summary>
/// <param name="Folder">The folder's full path.</param>
/// <param name="Count">How many.</param>
/// <param name="Names">The names of the first few (at most <see cref="NewFiles.MaxSamples"/>).</param>
public sealed record NewFolderFiles(string Folder, int Count, IReadOnlyList<string> Names);
