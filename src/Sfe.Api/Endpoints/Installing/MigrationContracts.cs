using Otools.Net.Sfe.Api.Maintenance;
using Otools.Net.Sfe.Core.Upgrades;

namespace Otools.Net.Sfe.Api.Endpoints.Installing;

/// <summary>Where the install's update is, as the update page shows it.</summary>
/// <param name="Status">Whether an update is due, running, done or failed.</param>
/// <param name="AppVersion">This version of SFE.</param>
/// <param name="DatabaseVersion">The version the install belongs to; null when unknown (installs before
/// 1.37.0).</param>
/// <param name="Changes">The changelog of the versions after it up to this one, newest first (while an update is
/// due).</param>
/// <param name="Log">What the update did so far; empty for who doesn't send the setup code (it names folders of the
/// server).</param>
/// <param name="Error">Why the update stopped or the database can't be read; without the setup code, only that it
/// did.</param>
/// <param name="CodeConfigured">The server has a setup code long enough (configured, or made by itself): the update can
/// be confirmed.</param>
/// <param name="CodeTooShort">The setup code configured is shorter than <paramref name="MinimumCodeLength"/>: the
/// update can't be confirmed until it is longer.</param>
/// <param name="MinimumCodeLength">The shortest setup code taken.</param>
/// <param name="Hosting">How the server runs (the page explains where to set the code).</param>
/// <param name="CodeGenerated">The code is the one the server made itself: shown in its console and kept in
/// <paramref name="CodeFile"/>.</param>
/// <param name="CodeFile">The file the code the server made is kept in; null otherwise.</param>
public sealed record MigrationInfo(
    MigrationStatus Status,
    string AppVersion,
    string? DatabaseVersion,
    IReadOnlyList<ChangelogEntry> Changes,
    IReadOnlyList<string> Log,
    string? Error,
    bool CodeConfigured,
    bool CodeTooShort,
    int MinimumCodeLength,
    HostingKind Hosting,
    bool CodeGenerated = false,
    string? CodeFile = null
);

/// <summary>The setup code that confirms an update.</summary>
/// <param name="Code">The code.</param>
public sealed record MigrationInput(string? Code);

/// <param name="Url">Where the browser downloads it, once, within <see cref="BackupDownloads.Lifetime"/>.</param>
/// <param name="FileName">The name the backup downloads as.</param>
/// <param name="Size">Its size in bytes.</param>
public sealed record BackupLink(string Url, string FileName, long Size);
