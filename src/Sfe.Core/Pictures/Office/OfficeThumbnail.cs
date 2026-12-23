namespace Otools.Net.Sfe.Core.Pictures.Office;

/// <summary>The picture an office document holds as its thumbnail.</summary>
/// <param name="Bytes">The picture as stored (JPEG or PNG).</param>
/// <param name="Demuxer">ffmpeg's reader for it on its standard input: <c>jpeg_pipe</c> or <c>png_pipe</c>.</param>
public sealed record OfficeThumbnail(byte[] Bytes, string Demuxer)
{
    /// <summary>
    /// The thumbnail as ffmpeg's input, read from its standard input (ffmpeg never opens the document).
    /// </summary>
    public PictureSource Source() =>
        new(
            PictureSource.PipeInput(Demuxer),
            [],
            (input, cancellationToken) => input.WriteAsync(Bytes, cancellationToken).AsTask(),
            Indexing.PixelSize.Unknown
        );
}
