namespace Otools.Net.Sfe.Core.Connections.S3;

/// <summary>
/// Copies an object inside the bucket whatever its size: one <c>CopyObject</c> up to
/// <see cref="S3Limits.CopyMultipartFrom"/>, else in ranges of <see cref="S3Limits.CopyPart"/>
/// (<c>UploadPartCopy</c>), given up (its parts dropped) on a failure.
/// </summary>
internal sealed class S3Copies(S3Objects objects, S3Limits limits)
{
    private readonly S3Multipart _multipart = new(objects);

    public async Task CopyAsync(S3Object source, string to, CancellationToken cancellationToken)
    {
        if (source.Size <= limits.CopyMultipartFrom)
        {
            await objects.CopyAsync(source.Key, to, cancellationToken);
            return;
        }
        var target = new S3PartTarget(to, await _multipart.CreateAsync(to, cancellationToken));
        try
        {
            var tags = new List<string>();
            for (long from = 0; from < source.Size; from += limits.CopyPart)
            {
                var last = Math.Min(from + limits.CopyPart, source.Size) - 1;
                tags.Add(
                    await _multipart.CopyPartAsync(target, tags.Count + 1, source.Key, (from, last), cancellationToken)
                );
            }
            await _multipart.CompleteAsync(target, tags, cancellationToken);
        }
        catch
        {
            await _multipart.AbortAsync(target);
            throw;
        }
    }
}
