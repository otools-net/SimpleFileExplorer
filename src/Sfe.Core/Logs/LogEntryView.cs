using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Core.Logs;

/// <param name="Id">The entry's id: later entries have greater ones.</param>
/// <param name="Timestamp">When it was logged.</param>
/// <param name="Level">Its level.</param>
/// <param name="Category">The logger's name.</param>
/// <param name="Message">What the logger wrote.</param>
/// <param name="Exception">The exception logged with it, if any.</param>
/// <summary>An entry of the server's log, as the log page shows it.</summary>
/// <param name="TenantId">The library whose services logged it; null for the server's own.</param>
public sealed record LogEntryView(
    long Id,
    DateTimeOffset Timestamp,
    LogEntryLevel Level,
    string Category,
    string Message,
    string? Exception,
    int? TenantId
);
