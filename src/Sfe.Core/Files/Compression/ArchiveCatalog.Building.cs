using Microsoft.Data.Sqlite;
using Otools.Net.Sfe.Core.Options;

namespace Otools.Net.Sfe.Core.Files.Compression;

/// <summary>Building a catalog from an archive's list, on disk or in memory.</summary>
public sealed partial class ArchiveCatalog
{
    /// <summary>
    /// Reads the archive's list into a new catalog at <paramref name="catalogPath"/> (written beside it, then moved
    /// in: a cut build leaves no catalog that looks whole). Memory stays flat: rows go in batches, the folder cache is
    /// bounded, and the archive is read as a stream.
    /// </summary>
    public static ArchiveCatalog Build(
        string archivePath,
        ArchiveFormat format,
        string catalogPath,
        ArchiveOptions options,
        IProgress<long>? progress = null,
        CancellationToken cancel = default
    )
    {
        var building = catalogPath + ".building";
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(catalogPath)!);
        File.Delete(building);
        try
        {
            using (var connection = Connect(building, SqliteOpenMode.ReadWriteCreate, inMemory: false))
                Fill(connection, archivePath, format, options, null, progress, cancel);
            File.Move(building, catalogPath, overwrite: true);
            return new ArchiveCatalog(catalogPath);
        }
        catch
        {
            File.Delete(building);
            throw;
        }
    }

    /// <summary>
    /// Reads the list of an archive whose names are encrypted, with its <paramref name="password"/>, into a catalog in
    /// memory: the names never reach the disk. The catalog lives as long as <paramref name="keeper"/> stays open.
    /// </summary>
    public static ArchiveCatalog BuildInMemory(
        string archivePath,
        ArchiveFormat format,
        string password,
        ArchiveOptions options,
        out SqliteConnection keeper,
        IProgress<long>? progress = null,
        CancellationToken cancel = default
    )
    {
        var name = "sfe-archive-" + Guid.NewGuid().ToString("N");
        keeper = Connect(name, SqliteOpenMode.Memory, inMemory: true);
        try
        {
            Fill(keeper, archivePath, format, options, password, progress, cancel);
            return new ArchiveCatalog(name, inMemory: true);
        }
        catch
        {
            keeper.Dispose();
            throw;
        }
    }

    private static void Fill(
        SqliteConnection connection,
        string archivePath,
        ArchiveFormat format,
        ArchiveOptions options,
        string? password,
        IProgress<long>? progress,
        CancellationToken cancel
    )
    {
        Execute(
            connection,
            """
            PRAGMA journal_mode = OFF;
            PRAGMA synchronous = OFF;
            PRAGMA cache_size = -16000;
            CREATE TABLE Info (Key TEXT PRIMARY KEY, Value TEXT) WITHOUT ROWID;
            CREATE TABLE Folders (
                Id INTEGER PRIMARY KEY, ParentId INTEGER NOT NULL, Name TEXT NOT NULL COLLATE NOCASE,
                Depth INTEGER NOT NULL, Time INTEGER,
                Folders INTEGER NOT NULL DEFAULT 0, Files INTEGER NOT NULL DEFAULT 0,
                AllFiles INTEGER NOT NULL DEFAULT 0, Size REAL NOT NULL DEFAULT 0, Packed REAL NOT NULL DEFAULT 0);
            CREATE INDEX FoldersByExactName ON Folders (ParentId, Name COLLATE BINARY);
            CREATE TABLE Entries (
                Id INTEGER PRIMARY KEY, FolderId INTEGER NOT NULL, Name TEXT NOT NULL COLLATE NOCASE,
                Kind INTEGER NOT NULL, Size INTEGER NOT NULL, Packed INTEGER NOT NULL, Time INTEGER,
                Encrypted INTEGER NOT NULL, Locator INTEGER NOT NULL, Method INTEGER NOT NULL,
                Crc INTEGER NOT NULL, Cipher INTEGER NOT NULL, CipherInfo INTEGER NOT NULL);
            CREATE TABLE LeftOut (Name TEXT NOT NULL, Reason TEXT NOT NULL);
            INSERT INTO Folders (Id, ParentId, Name, Depth) VALUES (1, 0, '', 0);
            """
        );
        var writer = new Writer(connection, options.MaxDepth);
        string? stopped = null;
        var needsPassword = false;
        try
        {
            foreach (
                var entry in ArchiveReader.ReadEntries(
                    archivePath,
                    format,
                    cancel,
                    password,
                    options.MaxSevenZipListMegabytes * 1024L * 1024
                )
            )
            {
                if (writer.Entries >= options.MaxEntries)
                {
                    stopped =
                        $"The archive holds more than {options.MaxEntries:N0} entries: only the first are listed.";
                    break;
                }
                writer.Add(entry);
                if (writer.Entries % BatchRows == 0)
                {
                    writer.Commit();
                    progress?.Report(writer.Entries);
                }
            }
        }
        catch (ArchiveException error)
        {
            stopped = error.Message;
            needsPassword = error.NeedsPassword;
        }
        writer.Commit();
        writer.Finish(format, stopped, needsPassword);
        progress?.Report(writer.Entries);
    }
}
