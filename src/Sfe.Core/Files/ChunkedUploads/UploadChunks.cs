using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Files.FileChanges;

namespace Otools.Net.Sfe.Core.Files.ChunkedUploads;

/// <summary>
/// The chunks of an upload (agents/docs/features/uploads.md), appended at the offset the server has: a chunk at another
/// offset is refused with the current one, so a browser that lost a reply resends from there.
/// </summary>
public sealed class UploadChunks(UploadRecords records, ILogger<Uploads> logger)
{
    /// <summary>
    /// Appends <paramref name="body"/> at <paramref name="offset"/>: refused
    /// (<see cref="FileOperationStatus.Conflict"/>, with the upload) when the server has another offset, or when it
    /// would pass the size; dropped (<see cref="UploadChunkResult.Damaged"/>) when its bytes don't match
    /// <paramref name="sha256"/> (<see cref="ChunkDigest"/>).
    /// </summary>
    public async Task<UploadChunkResult> AppendAsync(
        string id,
        long offset,
        Stream body,
        CancellationToken cancellationToken = default,
        byte[]? sha256 = null
    )
    {
        var gate = records.GateOf(id);
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (records.Find(id) is not { } upload || !File.Exists(records.PartPath(id)))
            {
                return new UploadChunkResult(
                    FileOperationStatus.NotFound,
                    null,
                    "This upload is not there any more: start it again."
                );
            }

            if (offset != upload.Received)
            {
                return new UploadChunkResult(
                    FileOperationStatus.Conflict,
                    upload,
                    $"The server has {upload.Received} bytes of it."
                );
            }

            var (received, refused) = await WriteAsync(upload, body, sha256, cancellationToken);
            if (refused is not null)
                return refused;
            upload = upload with { Received = received, LastActivity = DateTimeOffset.UtcNow };
            records.Save(upload);
            return new UploadChunkResult(FileOperationStatus.Done, upload);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// Writes a chunk after what the upload has, flushed to the disk: the bytes the upload has then, or why the chunk
    /// was refused (too large, past the size, not matching <paramref name="sha256"/>: nothing of it kept).
    /// </summary>
    private async Task<(long Received, UploadChunkResult? Refused)> WriteAsync(
        UploadInfo upload,
        Stream body,
        byte[]? sha256,
        CancellationToken cancellationToken
    )
    {
        var received = upload.Received;
        var buffer = new byte[81920];
        using var hash = sha256 is null ? null : IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using var part = new FileStream(
            records.PartPath(upload.Id),
            FileMode.Open,
            FileAccess.Write,
            FileShare.None,
            1,
            FileOptions.Asynchronous
        );
        // Bytes past what was stored (a write cut off before the record was saved) are dropped.
        part.SetLength(received);
        part.Position = received;
        try
        {
            int read;
            while ((read = await body.ReadAsync(buffer, cancellationToken)) > 0)
            {
                if (received + read > upload.Size || received + read - upload.Received > Uploads.MaxChunkBytes)
                {
                    part.SetLength(upload.Received);
                    return (
                        upload.Received,
                        TooMuch(upload, received + read - upload.Received > Uploads.MaxChunkBytes)
                    );
                }
                hash?.AppendData(buffer, 0, read);
                await part.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                received += read;
            }
            if (sha256 is not null && !ChunkDigest.Matches(sha256, hash!.GetHashAndReset()))
            {
                part.SetLength(upload.Received);
                logger.LogWarning("A chunk of the upload of {Name} was damaged on the way: asked again", upload.Name);
                var damaged = new UploadChunkResult(FileOperationStatus.Invalid, upload, ChunkDigest.Mismatch, true);
                return (upload.Received, damaged);
            }
            await part.FlushAsync(cancellationToken);
            part.Flush(flushToDisk: true);
            return (received, null);
        }
        catch
        {
            // A connection lost mid-chunk: only what was stored before it counts.
            part.SetLength(upload.Received);
            throw;
        }
    }

    private static UploadChunkResult TooMuch(UploadInfo upload, bool chunkTooLarge) =>
        new(
            FileOperationStatus.Invalid,
            upload,
            chunkTooLarge
                ? $"A chunk may carry {Uploads.MaxChunkBytes / 1024 / 1024} MB at most."
                : "This is more bytes than the size given at the start."
        );
}
