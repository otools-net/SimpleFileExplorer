using System.Diagnostics;
using Microsoft.Data.Sqlite;

namespace Otools.Net.Sfe.Core.Backup;

/// <summary>
/// SQLite's online backup of one database into another, waiting out a moment's lock. Microsoft.Data.Sqlite gives the
/// backup no busy handler: a lock held for an instant by another connection (a write, the checkpoint of the last
/// connection closing) failed it at once with "database is locked", and the backup with it (a 500 on the update page).
/// </summary>
internal static class SqliteCopy
{
    /// <summary>How long a lock on either database is waited for before the backup fails.</summary>
    internal static readonly TimeSpan BusyWait = TimeSpan.FromSeconds(30);

    private const int Busy = 5; // SQLITE_BUSY
    private const int Locked = 6; // SQLITE_LOCKED

    /// <summary>Copies <paramref name="from"/> into <paramref name="to"/> (both open).</summary>
    internal static void Run(SqliteConnection from, SqliteConnection to)
    {
        var milliseconds = (int)BusyWait.TotalMilliseconds;
        SetBusyTimeout(from, milliseconds);
        SetBusyTimeout(to, milliseconds);
        var clock = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                from.BackupDatabase(to);
                return;
            }
            // SQLite's busy handler doesn't cover every case (a reader of a WAL database meeting a checkpoint).
            catch (SqliteException ex) when (ex.SqliteErrorCode is Busy or Locked && clock.Elapsed < BusyWait)
            {
                Thread.Sleep(100);
            }
        }
    }

    private static void SetBusyTimeout(SqliteConnection connection, int milliseconds)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"PRAGMA busy_timeout = {milliseconds}";
        command.ExecuteNonQuery();
    }
}
