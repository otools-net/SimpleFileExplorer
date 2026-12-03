using System.IO.Compression;
using Otools.Net.Sfe.Core.Files.Compression.Writing;
using Otools.Net.Sfe.Core.Files.Jobs;

namespace Otools.Net.Sfe.Core.Files.ZipArchives;

/// <summary>Where a zip of <see cref="Archives"/> goes: a download, or a file of the library.</summary>
public sealed partial class Archives
{
    /// <summary>Where the walk puts what it finds: the download's zip, or SFE's own writer.</summary>
    private interface IZipTarget
    {
        Task AddFolderAsync(string name, DateTime modified);

        Task AddFileAsync(string name, DateTime modified, Stream input, string extension);

        Task AddNoteAsync(string name, byte[] text);
    }

    /// <summary>A download (.NET's zip, streamed): text compressed fast, the rest stored.</summary>
    private sealed class DownloadTarget(ZipArchive zip, CancellationToken cancellationToken) : IZipTarget
    {
        public Task AddFolderAsync(string name, DateTime modified)
        {
            zip.CreateEntry(name + "/").LastWriteTime = ZipTime(modified);
            return Task.CompletedTask;
        }

        public async Task AddFileAsync(string name, DateTime modified, Stream input, string extension)
        {
            var entry = zip.CreateEntry(
                name,
                Compressible.Contains(extension) ? CompressionLevel.Fastest : CompressionLevel.NoCompression
            );
            entry.LastWriteTime = ZipTime(modified);
            await using var target = await entry.OpenAsync(cancellationToken);
            await input.CopyToAsync(target, CopyBuffer, cancellationToken);
        }

        public async Task AddNoteAsync(string name, byte[] text)
        {
            var entry = zip.CreateEntry(name, CompressionLevel.Fastest);
            await using var target = await entry.OpenAsync(cancellationToken);
            await target.WriteAsync(text, cancellationToken);
        }
    }

    /// <summary>
    /// A compression into the library: SFE's writer, at the level asked, files already compressed stored when asked.
    /// </summary>
    private sealed class CompressTarget(ZipWriter writer, CompressOptions options, CancellationToken cancellationToken)
        : IZipTarget
    {
        public Task AddFolderAsync(string name, DateTime modified)
        {
            writer.AddFolder(name, modified);
            return Task.CompletedTask;
        }

        public async Task AddFileAsync(string name, DateTime modified, Stream input, string extension)
        {
            var level = options.SkipCompressed && AlreadyCompressed.Contains(extension) ? 0 : options.Level;
            await writer.AddFileAsync(
                new ZipEntrySource(name, modified, input),
                level,
                options.Read,
                cancellationToken
            );
            options.Written?.Invoke(writer.Length);
        }

        public async Task AddNoteAsync(string name, byte[] text)
        {
            await writer.AddFileAsync(
                new ZipEntrySource(name, DateTime.Now, new MemoryStream(text)),
                Math.Max(1, options.Level),
                null,
                cancellationToken
            );
        }
    }
}
