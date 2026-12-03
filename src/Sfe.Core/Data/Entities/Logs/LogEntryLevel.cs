namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// The level of a <see cref="LogEntry"/>: <see cref="Microsoft.Extensions.Logging.LogLevel"/>'s numbers (stored as they
/// were before this enum), plus <see cref="SecurityWarning"/> for what someone did against the server's protections
/// (wrong passwords, lockouts, wrong setup codes, account recoveries): <see cref="Logs.SecurityLog"/>.
/// </summary>
public enum LogEntryLevel
{
    /// <summary>Step by step detail.</summary>
    Trace = 0,

    /// <summary>Detail for finding a problem.</summary>
    Debug = 1,

    /// <summary>What happened, in the normal course.</summary>
    Information = 2,

    /// <summary>Something went wrong, and the server went on.</summary>
    Warning = 3,

    /// <summary>Something failed.</summary>
    Error = 4,

    /// <summary>The server or a library can't go on.</summary>
    Critical = 5,

    /// <summary>
    /// A warning logged with <see cref="Logs.SecurityLog.Event"/> (6 is <c>LogLevel.None</c>, never stored).
    /// </summary>
    SecurityWarning = 7,
}
