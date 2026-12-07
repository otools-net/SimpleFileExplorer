using Microsoft.Extensions.Logging;

namespace Otools.Net.Sfe.Core.Thumbnails;

/// <summary>
/// Whether the ffmpeg found has an optional reader: SVG drawings need its librsvg decoder, which builds of ffmpeg for
/// Linux distributions have and many Windows builds don't. Asked once (<c>ffmpeg -decoders</c>).
/// </summary>
public sealed class FfmpegDecoders(Ffmpeg ffmpeg, ILogger<FfmpegDecoders> logger)
{
    private Task<HashSet<string>>? _decoders;

    /// <summary>ffmpeg can draw SVG drawings (its librsvg decoder).</summary>
    public async Task<bool> CanDrawSvgAsync() => (await DecodersAsync()).Contains("librsvg");

    private Task<HashSet<string>> DecodersAsync()
    {
        if (!ffmpeg.IsAvailable)
            return Task.FromResult(new HashSet<string>());
        return LazyInitializer.EnsureInitialized(ref _decoders, ReadAsync);
    }

    private async Task<HashSet<string>> ReadAsync()
    {
        try
        {
            using var output = new MemoryStream();
            await ffmpeg.RunAsync(["-hide_banner", "-decoders"], TimeSpan.FromSeconds(10), output);
            var names = Parse(System.Text.Encoding.UTF8.GetString(output.ToArray()));
            if (!names.Contains("librsvg"))
                logger.LogInformation("ffmpeg has no librsvg decoder: SVG drawings get no thumbnail");
            return names;
        }
        catch (Exception ex)
            when (ex
                    is IOException
                        or InvalidOperationException
                        or TimeoutException
                        or System.ComponentModel.Win32Exception
            )
        {
            logger.LogWarning(ex, "Cannot read the decoders of ffmpeg: SVG drawings get no thumbnail");
            return [];
        }
    }

    /// <summary>
    /// The names in the output of <c>ffmpeg -decoders</c>: lines as <c> V....D librsvg   Librsvg rasterizer</c> after
    /// the <c>------</c> line (flags, name, description).
    /// </summary>
    internal static HashSet<string> Parse(string output) =>
        output
            .Split('\n')
            .SkipWhile(line => !line.TrimStart().StartsWith("--", StringComparison.Ordinal))
            .Skip(1)
            .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Where(parts => parts.Length >= 2)
            .Select(parts => parts[1])
            .ToHashSet(StringComparer.Ordinal);
}
