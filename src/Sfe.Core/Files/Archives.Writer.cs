using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Files;

/// <summary>The writer walking the items of a zip of <see cref="Archives"/> into it.</summary>
public sealed partial class Archives
{
    /// <summary>
    /// Where a walk writes, the zip's largest size in bytes (0: no limit), and the zip being written when it is in the
    /// library (<see cref="Exclude"/>, a real path: never put into itself).
    /// </summary>
    private sealed record ZipWalk(IZipTarget Target, long MaxBytes, string? Exclude)
    {
        public bool IsExcluded(string real) => Exclude is not null && LibraryPaths.PathComparer.Equals(real, Exclude);
    }

    private sealed class Writer(
        ZipWalk walk,
        IArchiveAccess access,
        ILogger logger,
        CancellationToken cancellationToken
    )
    {
        public int Files { get; private set; }
        public long Bytes { get; private set; }
        public List<string> LeftOut { get; } = [];

        public async Task AddFolderAsync(string full, string real, string path, string entryName)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // Its own entry, so that an empty folder is in the zip too.
            await walk.Target.AddFolderAsync(entryName, Directory.GetLastWriteTime(full));
            IEnumerable<FileSystemInfo> entries;
            try
            {
                entries = new DirectoryInfo(full).EnumerateFileSystemInfos(
                    "*",
                    new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = true }
                );
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(ex, "Zip: cannot read the folder {Path}", path);
                LeftOut.Add(path + "/");
                return;
            }

            foreach (var entry in entries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var entryPath = path.Length == 0 ? entry.Name : $"{path}/{entry.Name}";
                var entryReal = Path.Join(real, entry.Name);
                // The server's own files and the work folder: as if they weren't there. Nor the zip being written.
                if (access.IsProtectedReal(entryReal) || walk.IsExcluded(entryReal))
                    continue;
                // Links are never followed (out of the library, or round in circles).
                if (entry.LinkTarget is not null)
                {
                    LeftOut.Add(entryPath);
                    continue;
                }
                var name = $"{entryName}/{EntryName(entry.Name)}";
                if (entry is DirectoryInfo)
                {
                    switch (access.Check(entryPath))
                    {
                        case ArchiveVerdict.Hidden:
                            continue;
                        case ArchiveVerdict.Refused:
                            LeftOut.Add(entryPath + "/");
                            continue;
                    }
                    await AddFolderAsync(entry.FullName, entryReal, entryPath, name);
                }
                else
                {
                    await AddFileAsync(entry.FullName, entryPath, name);
                }
            }
        }

        public async Task AddFileAsync(string full, string path, string entryName)
        {
            FileStream input;
            try
            {
                input = new FileStream(
                    full,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete,
                    CopyBuffer,
                    FileOptions.Asynchronous | FileOptions.SequentialScan
                );
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(ex, "Zip: cannot read {Path}", path);
                LeftOut.Add(path);
                return;
            }

            await using (input)
            {
                if (walk.MaxBytes > 0 && Bytes + input.Length > walk.MaxBytes)
                {
                    throw new ArchiveTooLargeException(
                        $"The zip would be larger than the {walk.MaxBytes / 1024 / 1024:N0} MB allowed."
                    );
                }

                var counted = new CountingStream(input);
                await walk.Target.AddFileAsync(
                    entryName,
                    File.GetLastWriteTime(full),
                    counted,
                    Path.GetExtension(full)
                );
                Bytes += counted.Total;
            }
            Files++;
        }

        public async Task AddNoteAsync()
        {
            var text = new StringBuilder(
                "Left out of this zip (links, files that could not be read, folders you may not download):\r\n\r\n"
            );
            foreach (var path in LeftOut.Take(MaxLeftOutListed))
                text.Append(path).Append("\r\n");
            if (LeftOut.Count > MaxLeftOutListed)
                text.Append($"… and {LeftOut.Count - MaxLeftOutListed:N0} more.\r\n");
            await walk.Target.AddNoteAsync(LeftOutEntry, Encoding.UTF8.GetBytes(text.ToString()));
        }
    }

    /// <summary>A file read through, counting what it gives.</summary>
    private sealed class CountingStream(Stream inner) : Stream
    {
        public long Total { get; private set; }

        public override bool CanRead => true;
        public override bool CanSeek => inner.CanSeek;
        public override bool CanWrite => false;
        public override long Length => inner.Length;
        public override long Position
        {
            get => inner.Position;
            set => throw new NotSupportedException();
        }

        public override void Flush() { }

        public override int Read(byte[] buffer, int offset, int count) => Count(inner.Read(buffer, offset, count));

        public override async ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default
        ) => Count(await inner.ReadAsync(buffer, cancellationToken));

        public override Task<int> ReadAsync(
            byte[] buffer,
            int offset,
            int count,
            CancellationToken cancellationToken
        ) => ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        private int Count(int read)
        {
            Total += read;
            return read;
        }
    }
}
