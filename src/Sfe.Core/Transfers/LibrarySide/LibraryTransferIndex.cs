using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Core.Transfers.LibrarySide;

/// <summary>
/// What a transfer keeps up to date while it writes into the library (<see cref="LibraryTransfers"/>): the scans held
/// off the folders it writes, the files it wrote indexed, and the listings told.
/// </summary>
public sealed record LibraryTransferIndex(ScanCoordinator Scans, DirectoryIndexer Indexer, LibraryBrowser Browser);
