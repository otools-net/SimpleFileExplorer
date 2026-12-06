using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Options;

namespace Otools.Net.Sfe.Core.Thumbnails;

/// <summary>The ffmpeg executable shared by thumbnails and trickplay: found once, run with a time limit.</summary>
public sealed class Ffmpeg
{
    private readonly IOptionsMonitor<SfeOptions> _options;
    private readonly ILogger<Ffmpeg> _logger;
    private readonly Lazy<string?> _path;

    /// <summary>ffmpeg as the settings name it, looked for at the first use.</summary>
    public Ffmpeg(IOptionsMonitor<SfeOptions> options, ILogger<Ffmpeg> logger)
    {
        _options = options;
        _logger = logger;
        _path = new Lazy<string?>(Locate);
        _banner = new Lazy<Task<string?>>(ReadBannerAsync);
        _allowedFormats = new Lazy<Task<string?>>(ReadAllowedFormatsAsync);
    }

    /// <summary>Full path of the executable, or null when it can't be found.</summary>
    public string? ExecutablePath => _path.Value;

    /// <summary>
    /// The executable as configured (<c>Thumbnails:FfmpegPath</c>): a path, or a name looked up on PATH.
    /// </summary>
    public string Configured => _options.CurrentValue.Thumbnails.FfmpegPath;

    /// <summary>ffmpeg was found.</summary>
    public bool IsAvailable => ExecutablePath is not null;

    /// <summary>
    /// Runs ffmpeg with <paramref name="arguments"/>; standard output is copied to <paramref name="output"/>.
    /// </summary>
    /// <returns>The exit code and the error output.</returns>
    /// <exception cref="TimeoutException">ffmpeg ran longer than <paramref name="timeout"/> (it is killed).</exception>
    public Task<(int ExitCode, string Errors)> RunAsync(
        IEnumerable<string> arguments,
        TimeSpan timeout,
        Stream? output = null,
        CancellationToken cancellationToken = default
    ) => RunAsync(arguments, timeout, output, input: null, cancellationToken);

    /// <summary>
    /// <see cref="RunAsync(IEnumerable{string}, TimeSpan, Stream?, CancellationToken)"/>, <paramref name="input"/>
    /// writing ffmpeg's standard input (closed once it returns; ffmpeg may close it first, having read enough).
    /// </summary>
    public async Task<(int ExitCode, string Errors)> RunAsync(
        IEnumerable<string> arguments,
        TimeSpan timeout,
        Stream? output,
        Func<Stream, CancellationToken, Task>? input,
        CancellationToken cancellationToken = default
    )
    {
        var start = new ProcessStartInfo(
            ExecutablePath ?? throw new InvalidOperationException("ffmpeg is not available.")
        )
        {
            RedirectStandardInput = input is not null,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);

        using var process = Process.Start(start) ?? throw new InvalidOperationException("Cannot start ffmpeg.");
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(timeout);
        var stdout = process.StandardOutput.BaseStream.CopyToAsync(output ?? Stream.Null, limit.Token);
        var stderr = process.StandardError.ReadToEndAsync(limit.Token);
        var stdin = input is null
            ? Task.CompletedTask
            : FeedAsync(process.StandardInput.BaseStream, input, limit.Token);
        try
        {
            await Task.WhenAll(stdout, stderr, stdin, process.WaitForExitAsync(limit.Token));
        }
        catch (Exception ex)
        {
            // Also when writing the output failed (a viewer gone from a stream): ffmpeg would keep running unseen.
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
                // Exited in the meantime.
            }

            if (ex is not OperationCanceledException)
                throw;
            cancellationToken.ThrowIfCancellationRequested();
            // Not a failure of the file: a busy host or a slow network drive can make ffmpeg time out.
            throw new TimeoutException($"ffmpeg timed out after {timeout.TotalSeconds:0} s.");
        }

        return (process.ExitCode, stderr.Result);
    }

    /// <summary>Writes ffmpeg's standard input, then closes it so that ffmpeg sees its end.</summary>
    private static async Task FeedAsync(
        Stream stdin,
        Func<Stream, CancellationToken, Task> input,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await input(stdin, cancellationToken);
        }
        catch (IOException)
        {
            // ffmpeg closed its input: it read what it needed, or stopped on an error it reports itself.
        }
        finally
        {
            try
            {
                await stdin.DisposeAsync();
            }
            catch (IOException)
            {
                // Already closed on ffmpeg's side.
            }
        }
    }

    /// <summary>
    /// The arguments opening <paramref name="fullPath"/>, a file of the library (anyone's content), as ffmpeg's input:
    /// read from the disk only, never an address (<c>-protocol_whitelist file</c>), and only by a reader of real media
    /// (<see cref="FfmpegDemuxers"/>), so that a script named as a video opens nothing else. Options of the input
    /// (<c>-ss</c>…) go before them.
    /// </summary>
    public async Task<IReadOnlyList<string>> LibraryInputAsync(string fullPath)
    {
        List<string> input = ["-protocol_whitelist", "file"];
        if (await _allowedFormats.Value is { } formats)
            input.AddRange(["-format_whitelist", formats]);
        input.AddRange(["-i", fullPath]);
        return input;
    }

    /// <summary>
    /// <see cref="LibraryInputAsync"/> for a file of a connection in the connections' cache: only a file inside that
    /// cache's folder, and only when its bytes, read again now, are a picture, video or audio file
    /// (<see cref="Connections.Previews.MediaSniffer"/>): a playlist, a script or a page named as media never
    /// reaches ffmpeg.
    /// </summary>
    /// <exception cref="InvalidOperationException">The file is outside the cache or not media.</exception>
    public Task<IReadOnlyList<string>> ConnectionInputAsync(Connections.Previews.CachedContent content)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(content.Root)) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(content.FullPath);
        if (!full.StartsWith(root, Paths.LibraryPaths.PathComparison))
            throw new InvalidOperationException("Only files of the connections' cache are given to ffmpeg here.");
        if (content.Media is null || Connections.Previews.MediaSniffer.DetectFile(full) is null)
        {
            throw new InvalidOperationException(
                "The file is not a picture, video or audio file: ffmpeg won't open it."
            );
        }

        return LibraryInputAsync(full);
    }

    private readonly Lazy<Task<string?>> _allowedFormats;

    private async Task<string?> ReadAllowedFormatsAsync()
    {
        if (!IsAvailable)
            return null;
        try
        {
            var output = new MemoryStream();
            await RunAsync(["-hide_banner", "-demuxers"], TimeSpan.FromSeconds(10), output);
            var allowed = FfmpegDemuxers.AllowedList(System.Text.Encoding.UTF8.GetString(output.ToArray()));
            if (allowed is null)
            {
                _logger.LogWarning(
                    "ffmpeg does not list its formats (-demuxers): library files are opened by any of them"
                );
            }

            return allowed;
        }
        catch (Exception ex)
            when (ex
                    is IOException
                        or InvalidOperationException
                        or TimeoutException
                        or System.ComponentModel.Win32Exception
            )
        {
            _logger.LogWarning(ex, "Cannot read the formats of ffmpeg: library files are opened by any of them");
            return null;
        }
    }

    /// <summary>
    /// The version ffmpeg reports (<c>7.1-full_build...</c>), read once; null when it is missing or says none.
    /// </summary>
    public async Task<string?> GetVersionAsync() => await _banner.Value is { } banner ? ParseVersion(banner) : null;

    /// <summary>
    /// The last year of ffmpeg's copyright line (<c>2000-2024</c>): when its source was released, read with the
    /// version. Distributions patch older versions, so it says how old the code is, not that it is unsafe.
    /// </summary>
    public async Task<int?> GetSourceYearAsync() => await _banner.Value is { } banner ? ParseSourceYear(banner) : null;

    /// <summary>The first line of <c>ffmpeg -version</c>, read once.</summary>
    private readonly Lazy<Task<string?>> _banner;

    private async Task<string?> ReadBannerAsync()
    {
        if (!IsAvailable)
            return null;
        try
        {
            var output = new MemoryStream();
            await RunAsync(["-hide_banner", "-version"], TimeSpan.FromSeconds(10), output);
            return System.Text.Encoding.UTF8.GetString(output.ToArray()).Split('\n', 2)[0].Trim();
        }
        catch (Exception ex)
            when (ex
                    is IOException
                        or InvalidOperationException
                        or TimeoutException
                        or System.ComponentModel.Win32Exception
            )
        {
            _logger.LogWarning(ex, "Cannot read the version of ffmpeg");
            return null;
        }
    }

    /// <summary>The word after "ffmpeg version" on the first line of <c>ffmpeg -version</c>.</summary>
    internal static string? ParseVersion(string output)
    {
        const string Prefix = "ffmpeg version ";
        var line = output.Split('\n', 2)[0].Trim();
        return
            line.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)
            && line[Prefix.Length..].Split(' ', 2)[0] is { Length: > 0 } version
            ? version
            : null;
    }

    /// <summary>
    /// The year after the dash in "Copyright (c) 2000-2024" on the first line of <c>ffmpeg -version</c>.
    /// </summary>
    internal static int? ParseSourceYear(string output)
    {
        var line = output.Split('\n', 2)[0];
        var match = System.Text.RegularExpressions.Regex.Match(line, @"Copyright \(c\) \d{4}-(\d{4})");
        return match.Success
            ? int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)
            : null;
    }

    private string? Locate()
    {
        var configured = _options.CurrentValue.Thumbnails.FfmpegPath;
        if (string.IsNullOrWhiteSpace(configured))
            return null;
        var found = Find(configured);
        if (found is null)
            _logger.LogWarning("ffmpeg not found at '{Path}': thumbnails and trickplay are disabled", configured);
        return found;
    }

    /// <summary>
    /// The file is named as ffmpeg's program (<c>ffmpeg</c>, <c>ffmpeg.exe</c> on Windows), whatever the case.
    /// </summary>
    public static bool IsFfmpegName(string path) =>
        Path.GetFileName(path) is var name
        && (
            name.Equals("ffmpeg", StringComparison.OrdinalIgnoreCase)
            || (OperatingSystem.IsWindows() && name.Equals("ffmpeg.exe", StringComparison.OrdinalIgnoreCase))
        );

    /// <summary>
    /// The executable <paramref name="configured"/> names: a file path, a folder holding it (or its <c>bin</c>), or a
    /// name looked up on PATH. Null when none exists.
    /// </summary>
    public static string? Find(string? configured)
    {
        if (string.IsNullOrWhiteSpace(configured))
            return null;
        configured = configured.Trim();
        var names = OperatingSystem.IsWindows() ? ["ffmpeg.exe", "ffmpeg"] : new[] { "ffmpeg" };

        if (
            Path.IsPathRooted(configured)
            || configured.Contains(Path.DirectorySeparatorChar)
            || configured.Contains(Path.AltDirectorySeparatorChar)
        )
        {
            if (File.Exists(configured))
                return configured;
            // A folder, as picked on the installation page: ffmpeg's own folder or the one of its download.
            return Directory.Exists(configured)
                ? new[] { configured, Path.Combine(configured, "bin") }
                    .SelectMany(dir => names.Select(name => Path.Combine(dir, name)))
                    .FirstOrDefault(File.Exists)
                : null;
        }

        var candidates =
            OperatingSystem.IsWindows() && !Path.HasExtension(configured)
                ? [configured + ".exe", configured]
                : new[] { configured };
        return (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .SelectMany(dir => candidates.Select(name => Path.Combine(dir, name)))
            .FirstOrDefault(File.Exists);
    }

    /// <summary>
    /// The version an ffmpeg executable reports, for a path not yet configured (the installation page).
    /// </summary>
    public static async Task<string?> ProbeVersionAsync(
        string executable,
        CancellationToken cancellationToken = default
    )
    {
        var start = new ProcessStartInfo(executable)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        start.ArgumentList.Add("-hide_banner");
        start.ArgumentList.Add("-version");
        try
        {
            using var process = Process.Start(start);
            if (process is null)
                return null;
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            limit.CancelAfter(TimeSpan.FromSeconds(10));
            var output = process.StandardOutput.ReadToEndAsync(limit.Token);
            var errors = process.StandardError.ReadToEndAsync(limit.Token);
            try
            {
                await Task.WhenAll(output, errors, process.WaitForExitAsync(limit.Token));
            }
            catch (OperationCanceledException)
            {
                process.Kill(entireProcessTree: true);
                return null;
            }

            return ParseVersion(output.Result);
        }
        catch (Exception ex)
            when (ex is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }
}
