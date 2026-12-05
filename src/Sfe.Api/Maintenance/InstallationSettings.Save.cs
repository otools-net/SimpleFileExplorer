using Otools.Net.Sfe.Api.LocalName;
using Otools.Net.Sfe.Api.Security.InstallChecks;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Thumbnails;

namespace Otools.Net.Sfe.Api.Maintenance;

/// <summary>The installation's values checked and saved (see <see cref="InstallationSettings"/>).</summary>
public sealed partial class InstallationSettings
{
    /// <summary>Checks and writes the changed values.</summary>
    /// <param name="input">The values typed.</param>
    /// <param name="libraryRoots"> The libraries' folders: ffmpeg is never taken from one, where whoever can add files
    /// would choose the program SFE runs.
    /// </param>
    /// <param name="visitor">Who saves: the mode's rules depend on it.</param>
    /// <returns>The errors by field (<c>root</c>, <c>port</c>, <c>ffmpegPath</c>, <c>mode</c>, <c>localName</c>), or
    /// the keys that changed.</returns>
    public (Dictionary<string, string[]>? Errors, IReadOnlyList<string> Changed) Save(
        InstallationInput input,
        IReadOnlyList<string> libraryRoots,
        InstallationVisitorInfo visitor
    )
    {
        var checks = new SaveChecks([], []);
        if (input.Root is not null)
            CheckRoot(input.Root, checks);
        if (input.Network is not null || input.Port is not null)
            CheckUrls(input, checks);
        if (input.FfmpegPath is not null)
            CheckFfmpeg(input.FfmpegPath, libraryRoots, checks);
        if (input.Mode is { } mode)
            CheckMode(mode, visitor, checks);
        if (input.RequireHttps is { } https) // never by SFE itself: only its administrator knows the proxy gives https
            checks.Values[RequireHttpsKey] = https.ToString();
        if (input.AnnounceName is { } announce)
            checks.Values[LocalNameEnabledKey] = announce.ToString();
        if (input.LocalName is not null)
            CheckLocalName(input.LocalName, checks);
        CheckLocks(input.Mode, checks);

        if (checks.Errors.Count > 0)
            return (checks.Errors, []);

        var changed = checks
            .Values.Where(v => !string.Equals(v.Value, _configuration[v.Key], StringComparison.Ordinal))
            .Select(v => v.Key)
            .ToList();
        if (changed.Count > 0)
            Write(checks.Values);
        return (null, changed);
    }

    private const string InvalidLocalName =
        "Use only letters, digits and hyphens, up to 63 of them, without a hyphen at the start or the end.";

    /// <summary>What a save found: the errors by field, the values to write by key.</summary>
    private sealed record SaveChecks(Dictionary<string, string[]> Errors, Dictionary<string, string?> Values);

    private static void CheckRoot(string typed, SaveChecks checks)
    {
        var root = typed.Trim() is { Length: > 0 } trimmed ? Full(trimmed) : null;
        if (root is null || !Directory.Exists(root))
            checks.Errors["root"] = ["This folder does not exist on the server."];
        else if (!CanList(root))
            checks.Errors["root"] = ["SFE cannot read this folder: check that the server's account may read it."];
        else
            checks.Values[RootKey] = root;
    }

    private void CheckUrls(InstallationInput input, SaveChecks checks)
    {
        var (port, network) = ParseUrls(_configuration[UrlsKey] ?? DefaultUrls);
        port = input.Port ?? port;
        network = input.Network ?? network;
        if (port is < 1 or > 65535)
            checks.Errors["port"] = ["A port is a number from 1 to 65535."];
        else
            checks.Values[UrlsKey] = $"http://{(network ? "*" : "localhost")}:{port}";
    }

    /// <summary>The name typed, lower case and without <c>.local</c>; empty = the default name.</summary>
    private static void CheckLocalName(string typed, SaveChecks checks)
    {
        var name = typed.Trim().ToLowerInvariant();
        if (name.EndsWith(".local", StringComparison.Ordinal))
            name = name[..^".local".Length];
        if (name.Length == 0)
            checks.Values[LocalNameKey] = null;
        else if (LocalNameSettings.IsValidName(name))
            checks.Values[LocalNameKey] = name;
        else
            checks.Errors["localName"] = [InvalidLocalName];
    }

    private static void CheckFfmpeg(string typed, IReadOnlyList<string> libraryRoots, SaveChecks checks)
    {
        var path = typed.Trim();
        if (path.Length == 0)
        {
            checks.Values[FfmpegKey] = null;
            return;
        }

        if (Ffmpeg.Find(LibraryPaths.ExpandHome(path)) is not { } found)
        {
            checks.Errors["ffmpegPath"] = ["No ffmpeg there: pick its program, or the folder it is in."];
            return;
        }

        if (FfmpegRefusal(Path.GetFullPath(found), libraryRoots) is { } refusal)
            checks.Errors["ffmpegPath"] = [refusal];
        else
            checks.Values[FfmpegKey] = found;
    }

    /// <summary>Why the program found at <paramref name="full"/> isn't taken as ffmpeg; null when it is.</summary>
    private static string? FfmpegRefusal(string full, IReadOnlyList<string> libraryRoots)
    {
        if (!Ffmpeg.IsFfmpegName(full))
            return "This program is not ffmpeg: pick ffmpeg itself, or the folder it is in.";
        var inLibrary = libraryRoots.Any(root =>
            LibraryPaths.NormalizeRoot(root) is var folder && full.StartsWith(folder, LibraryPaths.PathComparison)
        );
        return inLibrary ? "ffmpeg cannot be taken from a library folder: install it elsewhere on the server." : null;
    }

    private void CheckMode(ServerMode mode, InstallationVisitorInfo visitor, SaveChecks checks)
    {
        if (ModeRefusal(mode, visitor) is { } refusal)
            checks.Errors["mode"] = [refusal];
        else
            checks.Values[ModeKey] = mode.ToString();
    }

    /// <summary>Why <paramref name="mode"/> can't be chosen by <paramref name="visitor"/>; null when it can.</summary>
    private string? ModeRefusal(ServerMode mode, InstallationVisitorInfo visitor)
    {
        var configured = ServerModes.Configured(_configuration);
        if (!Enum.IsDefined(mode))
            return "Choose Local or External.";
        // An External server's administrator must not re-open, from the web, what External closes.
        if (mode == ServerMode.Local && visitor.SetupDone && configured == ServerMode.External)
        {
            return $"SFE is in External mode: it goes back to Local only in the server's configuration ({ModeKey} in "
                + $"{Path.GetFileName(FilePath)}, or the environment).";
        }

        // Local lets only this computer in: chosen from elsewhere, it would shut out whoever chose it.
        if (mode == ServerMode.Local && configured != ServerMode.Local && !visitor.OnThisComputer)
        {
            return "Local only lets this computer in: choose it from a browser on the server itself, "
                + "at http://localhost.";
        }

        return null;
    }

    /// <summary>
    /// Values set elsewhere, or that an External server takes from its configuration only, are refused.
    /// </summary>
    private void CheckLocks(ServerMode? mode, SaveChecks checks)
    {
        foreach (var key in checks.Values.Keys)
        {
            if (Field(key) is { Locked: true, LockedBy: var by })
            {
                checks.Errors[FieldName(key)] = [$"Set by {by}: change it there."];
            }
            // Local → External with a new folder or ffmpeg in the same save: External decides, as it would a moment
            // later.
            else if (key is RootKey or FfmpegKey && mode == ServerMode.External)
            {
                checks.Errors[FieldName(key)] =
                [
                    "An External server takes its library folder and ffmpeg from its configuration only: "
                        + "save them while Local, or set them there.",
                ];
            }
        }
    }
}
