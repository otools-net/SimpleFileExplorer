using Otools.Net.Sfe.Core.Indexing;

namespace Otools.Net.Sfe.Core.Pictures.Design;

/// <summary>
/// The composite picture of a Photoshop document as raw pixels for ffmpeg (<c>gray</c> or <c>rgb24</c>), at most
/// <see cref="MaxSide"/> pixels a side: a larger document is sampled every few rows and columns, and only the rows
/// sampled are read. Only the color channels are drawn (no alpha: Photoshop's composite is already on white); 16-bit
/// channels give their high byte, CMYK is turned into RGB without a color profile, indexed colors through the
/// document's palette.
/// </summary>
internal sealed class PsdComposite(string fullPath, PsdHeader header, PsdRows rows, byte[]? palette)
{
    /// <summary>The longer side given to ffmpeg, at most: the pictures shown are no larger.</summary>
    public const int MaxSide = 4096;

    private readonly int _step = (Math.Max(header.Width, header.Height) + MaxSide - 1) / MaxSide;

    /// <summary>The picture's size as given to ffmpeg.</summary>
    public PixelSize Size => new(Sampled(header.Width), Sampled(header.Height));

    /// <summary>The document's own size.</summary>
    public PixelSize Shown => new(header.Width, header.Height);

    /// <summary>ffmpeg's name of the pixels written.</summary>
    public string PixelFormat => IsGray ? "gray" : "rgb24";

    private bool IsGray => header.ColorChannels == 1 && header.Mode != PsdHeader.Indexed;

    private int Sampled(int length) => (length + _step - 1) / _step;

    /// <summary>Writes the picture to <paramref name="output"/>, row after row.</summary>
    public async Task WriteAsync(Stream output, CancellationToken cancellationToken)
    {
        using var file = File.OpenHandle(
            fullPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete
        );
        var channels = header.ColorChannels;
        var planes = new byte[channels][];
        for (var channel = 0; channel < channels; channel++)
            planes[channel] = new byte[header.RowBytes];
        var compressed = new byte[header.RowBytes + (header.RowBytes / 128) + 2];
        var size = Size;
        var pixel = IsGray ? 1 : 3;
        var line = new byte[size.Width * pixel];
        for (var y = 0; y < size.Height; y++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (var channel = 0; channel < channels; channel++)
                ReadRow(file, channel, y * _step, planes[channel], compressed);
            Compose(planes, line);
            await output.WriteAsync(line, cancellationToken);
        }
    }

    private void ReadRow(
        Microsoft.Win32.SafeHandles.SafeFileHandle file,
        int channel,
        int y,
        byte[] plane,
        byte[] compressed
    )
    {
        var (offset, length) = rows.Row(channel, y);
        var target = rows.IsCompressed ? compressed.AsSpan(0, Math.Min(length, compressed.Length)) : plane.AsSpan();
        var read = RandomAccess.Read(file, target, offset);
        if (rows.IsCompressed)
            PackBits.Decode(target[..read], plane);
        else
            plane.AsSpan(read).Clear();
    }

    /// <summary>One row of output pixels from the rows of the color channels.</summary>
    private void Compose(byte[][] planes, byte[] line)
    {
        var bytes = header.Depth / 8;
        for (int x = 0, at = 0; at < line.Length; x += _step)
        {
            var i = x * bytes;
            switch (header.ColorChannels)
            {
                case 1 when IsGray:
                    line[at++] = planes[0][i];
                    break;
                case 1:
                    var index = planes[0][i];
                    line[at++] = palette![index];
                    line[at++] = palette[256 + index];
                    line[at++] = palette[512 + index];
                    break;
                case 3:
                    line[at++] = planes[0][i];
                    line[at++] = planes[1][i];
                    line[at++] = planes[2][i];
                    break;
                default:
                    // Photoshop stores CMYK inverted (255 = no ink): white paper times the inks left.
                    var black = planes[3][i];
                    line[at++] = (byte)(planes[0][i] * black / 255);
                    line[at++] = (byte)(planes[1][i] * black / 255);
                    line[at++] = (byte)(planes[2][i] * black / 255);
                    break;
            }
        }
    }
}
