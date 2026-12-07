using Otools.Net.Sfe.Core.Connections.Uploading;
using Otools.Net.Sfe.Core.Files.Compression.Streams;

namespace Otools.Net.Sfe.Core.Connections.S3;

/// <summary>
/// Uploads to an S3 bucket. The parts SFE receives wait in a file of the server (<see cref="SpooledUploads"/>, the
/// session is its id), whatever their size: S3 takes parts of 5 MB at least, and the key is only known at the finish
/// (a name taken may give another). The finish then sends the file in one <c>PUT</c>, or in parts of
/// <see cref="S3Limits.PartSizeOf"/> from <see cref="S3Limits.MultipartFrom"/> on (each part tried twice; the upload
/// given up, its parts dropped, on a failure). The spool file goes only once the object is made.
/// </summary>
internal sealed class S3Uploads(SpooledUploads spools, S3Objects objects, S3Limits limits)
{
    private readonly S3Multipart _multipart = new(objects);

    public string Begin(long length) =>
        length > limits.MaxObject
            ? throw new RemoteStorageException(RemoteErrorKind.TooLarge, "An S3 storage takes files of up to 5 TB.")
            : spools.Begin(length);

    public Task AppendAsync(string upload, long offset, Stream part, CancellationToken cancellationToken) =>
        spools.AppendAsync(upload, offset, part, cancellationToken);

    /// <summary>Checks that all the bytes are there; <see cref="RemoteErrorKind.Refused"/> otherwise.</summary>
    public void CheckWhole(string upload, long length) => spools.OpenRead(upload, length).Dispose();

    /// <summary>Sends the upload's file to <paramref name="key"/>, then forgets its parts.</summary>
    public async Task SendAsync(string upload, string key, long length, CancellationToken cancellationToken)
    {
        if (length < limits.MultipartFrom)
            await objects.PutAsync(key, spools.OpenRead(upload, length), length, cancellationToken);
        else
            await SendInPartsAsync(upload, key, length, cancellationToken);
        spools.Remove(upload);
    }

    private async Task SendInPartsAsync(string upload, string key, long length, CancellationToken cancellationToken)
    {
        var target = new S3PartTarget(key, await _multipart.CreateAsync(key, cancellationToken));
        try
        {
            var size = limits.PartSizeOf(length);
            var tags = new List<string>();
            for (long from = 0; from < length; from += size)
            {
                var part = (From: from, Length: Math.Min(size, length - from));
                tags.Add(await SendPartAsync(upload, length, target, (tags.Count + 1, part), cancellationToken));
            }
            await _multipart.CompleteAsync(target, tags, cancellationToken);
        }
        catch
        {
            await _multipart.AbortAsync(target);
            throw;
        }
    }

    /// <summary>One part, read from the spool file; sent again once when the service failed on it.</summary>
    private async Task<string> SendPartAsync(
        string upload,
        long length,
        S3PartTarget target,
        (int Number, (long From, long Length) Bytes) part,
        CancellationToken cancellationToken
    )
    {
        for (var attempt = 1; ; attempt++)
        {
            // The slice owns the file: the request disposes it once sent.
            var slice = new SliceStream(spools.OpenRead(upload, length), part.Bytes.From, part.Bytes.Length);
            try
            {
                return await _multipart.UploadPartAsync(
                    target,
                    part.Number,
                    slice,
                    part.Bytes.Length,
                    cancellationToken
                );
            }
            catch (RemoteStorageException error) when (attempt == 1 && error.Kind == RemoteErrorKind.Unavailable)
            {
                await slice.DisposeAsync();
            }
        }
    }
}
