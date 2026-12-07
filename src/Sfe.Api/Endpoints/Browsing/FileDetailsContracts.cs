using Otools.Net.Sfe.Core.Files.PropertyReads;
using Otools.Net.Sfe.Core.Library;
using Otools.Net.Sfe.Core.Notes;

namespace Otools.Net.Sfe.Api.Endpoints.Browsing;

/// <summary>
/// What the details panel shows of a file or folder, in one answer (agents/docs/features/details-panel.md).
/// </summary>
/// <param name="Item">
/// As listings show it, with what the index knows (tags, rating, resolution, duration, date taken) and whether it is
/// one of the caller's favourites.
/// </param>
/// <param name="Details">What the disk says of it.</param>
/// <param name="CanChecksum">The caller may read the file whole for a checksum (right `files.download`).</param>
/// <param name="Access">What the caller may do with it and what the disk allows.</param>
/// <param name="Versions">
/// How many previous versions a file has; null for a folder, or when the caller may not open the file.
/// </param>
/// <param name="Shares">
/// How many working public links the caller made of it; null when the caller may not share it.
/// </param>
/// <param name="Photo">
/// The details of a picture or video that the index kept (date taken, camera, ISO, place), without reading the file;
/// null for other items, and until a scan has read them. `GET files/properties/photo` reads the file for the rest.
/// </param>
/// <param name="Note">The file's description; null for a folder, and for a file without one.</param>
public sealed record FileDetails(
    LibraryItem Item,
    ItemDetails Details,
    bool CanChecksum,
    ItemAccess? Access,
    int? Versions,
    int? Shares,
    PhotoProperties? Photo,
    FileNoteView? Note = null
);
