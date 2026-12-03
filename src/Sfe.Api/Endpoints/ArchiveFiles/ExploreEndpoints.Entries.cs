using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Net.Http.Headers;
using Otools.Net.Sfe.Api.Endpoints.Browsing;
using Otools.Net.Sfe.Api.Endpoints.Viewers;
using Otools.Net.Sfe.Api.Security.ExposureChecks;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Files.Compression;
using Otools.Net.Sfe.Core.Files.Compression.Catalogs;
using Otools.Net.Sfe.Core.Files.Compression.Reading;
using Otools.Net.Sfe.Core.Files.TextFiles;
using Otools.Net.Sfe.Core.Files.ZipArchives;
using Otools.Net.Sfe.Core.Options.FileHandling;

namespace Otools.Net.Sfe.Api.Endpoints.ArchiveFiles;

/// <summary>
/// One entry of an archive, opened by id or by path: its data for the viewer or to download, or its text (see
/// <see cref="ExploreEndpoints"/>).
/// </summary>
public static partial class ExploreEndpoints
{
    private static async Task<
        Results<FileStreamHttpResult, NotFound, ForbidHttpResult, ProblemHttpResult>
    > GetEntryAsync(
        [AsParameters] ExploreServices services,
        string archive,
        long id,
        string name,
        [AsParameters] ArchiveEntryQuery query
    )
    {
        var (_, options, _, _, _, _, _, _, _, context) = services;
        var (download, unlock) = query;
        var opened = await OpenEntryAsync(
            services,
            new EntryOpening(
                EpubEntries.PathOf(archive),
                new EntryKey(id, name, null),
                download == true ? null : options.CurrentValue.Files.Archives.MaxPreviewMegabytes * 1024L * 1024,
                unlock,
                Stored: true
            )
        );
        return Serve(context, opened, download);
    }

    private static async Task<
        Results<FileStreamHttpResult, NotFound, ForbidHttpResult, ProblemHttpResult>
    > GetEntryAtAsync(
        [AsParameters] ExploreServices services,
        string archive,
        string at,
        [AsParameters] ArchiveEntryQuery query
    )
    {
        var (_, options, _, _, _, _, _, _, _, context) = services;
        var (download, unlock) = query;
        var opened = await OpenEntryAsync(
            services,
            new EntryOpening(
                EpubEntries.PathOf(archive),
                new EntryKey(null, null, at),
                download == true ? null : options.CurrentValue.Files.Archives.MaxPreviewMegabytes * 1024L * 1024,
                unlock,
                Stored: true
            )
        );
        return Serve(context, opened, download);
    }

    private static Results<FileStreamHttpResult, NotFound, ForbidHttpResult, ProblemHttpResult> Serve(
        HttpContext context,
        OpenedEntry opened,
        bool? download
    )
    {
        if (opened.Refused is { } refused)
            return refused;
        var file = opened.File!;
        var contentType = LibraryEndpoints.ContentTypeOf(file.Name);
        var inline = download != true && LibraryEndpoints.OpensInline(contentType);
        var info = new FileInfo(opened.Full);
        context.Response.Headers[HeaderNames.ContentSecurityPolicy] = SecurityHeaders.FilePolicy;
        context.Response.Headers[HeaderNames.CacheControl] = "private, no-cache";
        // A stored zip entry is a slice of the archive: Range is answered (a video seeks in it).
        return TypedResults.Stream(
            opened.Data!,
            contentType,
            inline ? null : file.Name,
            lastModified: info.LastWriteTimeUtc,
            entityTag: new EntityTagHeaderValue($"\"{EntryTag(opened.Canonical, info, file.Id)}\""),
            enableRangeProcessing: opened.Data!.CanSeek
        );
    }

    private static async Task<Results<Ok<TextFile>, NotFound, ForbidHttpResult, ProblemHttpResult>> GetTextAsync(
        [AsParameters] ExploreServices services,
        [AsParameters] ArchiveTextQuery query,
        CancellationToken cancellationToken
    )
    {
        var (path, id, at, encoding, unlock) = query;
        if (encoding is not null && !TextCodec.ReadEncodings.Contains(encoding))
        {
            return TypedResults.Problem(
                $"`encoding` is one of {string.Join(", ", TextCodec.ReadEncodings)}.",
                statusCode: StatusCodes.Status400BadRequest
            );
        }

        if (id is null == at is null)
        {
            return TypedResults.Problem(
                "Give the entry's `id` or its path `at`.",
                statusCode: StatusCodes.Status400BadRequest
            );
        }

        var opened = await OpenEntryAsync(
            services,
            new EntryOpening(path, new EntryKey(id, null, at), TextEndpoints.MaxBytes, unlock)
        );
        if (opened.Refused is { } refused)
            return TextRefusal(refused);

        byte[] bytes;
        try
        {
            bytes = await ReadAllAsync(opened.Data!, cancellationToken);
        }
        catch (ArchiveException error)
        {
            return Unreadable(error.Message);
        }
        if (TextCodec.Decode(bytes, encoding) is not { } decoded)
        {
            return TypedResults.Problem(
                "It is not a text file.",
                statusCode: StatusCodes.Status415UnsupportedMediaType,
                type: TextEndpoints.NotTextType
            );
        }

        services.Context.Response.Headers.CacheControl = "no-store";
        return TypedResults.Ok(TextFileOf(opened, decoded, bytes.Length));
    }

    /// <summary>Why an entry isn't opened, as the answer of the text route (413 says to download it).</summary>
    private static Results<Ok<TextFile>, NotFound, ForbidHttpResult, ProblemHttpResult> TextRefusal(
        Results<FileStreamHttpResult, NotFound, ForbidHttpResult, ProblemHttpResult> refused
    )
    {
        return refused.Result switch
        {
            ForbidHttpResult forbid => forbid,
            ProblemHttpResult { StatusCode: StatusCodes.Status413PayloadTooLarge } => TypedResults.Problem(
                $"It is too large to be shown as text (more than {TextEndpoints.MaxBytes / (1024 * 1024)} MB): "
                    + $"download it instead.",
                statusCode: StatusCodes.Status413PayloadTooLarge,
                type: TooLargeType
            ),
            ProblemHttpResult problem => problem,
            _ => TypedResults.NotFound(),
        };
    }

    /// <summary>An entry's data read whole (the caller held it to its size), then closed.</summary>
    private static async Task<byte[]> ReadAllAsync(Stream data, CancellationToken cancellationToken)
    {
        await using var _ = data;
        using var buffer = new MemoryStream();
        await data.CopyToAsync(buffer, cancellationToken);
        return buffer.ToArray();
    }

    /// <summary>A text entry as the text route answers it: read only (an entry is never saved over).</summary>
    private static TextFile TextFileOf(OpenedEntry opened, DecodedText decoded, int size)
    {
        var archive = new FileInfo(opened.Full);
        return new TextFile(
            decoded.Text,
            decoded.Encoding,
            decoded.LineEnding,
            EntryTag(opened.Canonical, archive, opened.File!.Id),
            size,
            opened.File!.Entry.Time ?? archive.LastWriteTimeUtc,
            new TextAccess(false, false, false, false),
            decoded.LineEnding == "mixed" ? TextCodec.DominantLineEnding(decoded.Text) : decoded.LineEnding
        );
    }

    /// <summary>An entry's version: the archive as it is (its catalog's key) and the entry's id.</summary>
    private static string EntryTag(string canonical, FileInfo archive, long id) =>
        $"{ArchiveCatalogs.KeyOf(canonical, archive.Length, archive.LastWriteTimeUtc)[..16]}-{id:x}";

    /// <summary>
    /// An entry by its id (and its name, when given: it must be that), or by its path in the archive.
    /// </summary>
    private sealed record EntryKey(long? Id, string? Name, string? At);

    /// <summary>What <see cref="OpenEntryAsync"/> opens, and how: see there.</summary>
    private sealed record EntryOpening(string? Path, EntryKey Key, long? MaxSize, string? Unlock, bool Stored = false);

    /// <param name="Refused">Why it isn't opened (404, 403, a problem); else <paramref name="Data"/> is the entry's
    /// content, held to its declared size.</param>
    /// <param name="Data">The entry's content, held to its declared size; null when refused.</param>
    /// <param name="File">The entry; null when refused.</param>
    /// <param name="Full">The archive's full path.</param>
    /// <param name="Canonical">The archive's path in the library.</param>
    private sealed record OpenedEntry(
        Results<FileStreamHttpResult, NotFound, ForbidHttpResult, ProblemHttpResult>? Refused,
        Stream? Data,
        ArchiveFile? File,
        string Full,
        string Canonical
    );

    /// <summary>
    /// A file of an archive opened to be read (<c>files.view</c> and <c>files.download</c> at the archive): only from a
    /// list already read (it never starts one), found as its key says; refused larger than its maximum size (413),
    /// claiming more than the compression ratio allows (422), encrypted without the password (403), or when reaching
    /// it would unpack too much before it (413). <see cref="EntryOpening.Stored"/>: a stored, unencrypted zip entry
    /// comes as a seekable slice of the archive, whatever its size (nothing is unpacked).
    /// </summary>
    private static async Task<OpenedEntry> OpenEntryAsync(ExploreServices services, EntryOpening opening)
    {
        var (catalogs, _, _, _, _, unlocks, _, _, current, context) = services;
        var options = services.Options.CurrentValue;
        var (full, canonical, refused) = await ResolveAsync(services, opening.Path, Rights.ViewFiles, Rights.Download);
        var opener = new EntryOpener(full, canonical, options.Files.Archives);
        if (refused is { } forbidden)
            return opener.Refused(forbidden ? TypedResults.Forbid() : TypedResults.NotFound());

        var password = unlocks.PasswordFor(
            opening.Unlock,
            (await current.GetAsync()).TenantId,
            ArchiveUnlocks.OwnerOf(context),
            full
        );
        if (
            FormatOf(full, options) is not { } format
            || FindFile(catalogs, new(full, canonical, format), opening, password) is not { } file
        )
        {
            return opener.Refused(TypedResults.NotFound());
        }

        return opener.Hostile(file.Entry)
            ?? opener.TryStored(format, file, opening.Stored)
            ?? opener.Refusal(file.Entry, opening.MaxSize, password)
            ?? opener.Open(format, file, password);
    }

    /// <summary>The file <paramref name="opening"/> names in the archive's catalog; null when there is none.</summary>
    private static ArchiveFile? FindFile(
        ArchiveCatalogs catalogs,
        ExploredArchive archive,
        EntryOpening opening,
        string? password
    )
    {
        // An entry comes from a list already read: it never starts a read.
        if (
            CatalogOf(catalogs, archive, opening.Unlock, password, static () => false)
            is not { Status: ArchiveCatalogStatus.Ready, Catalog: { } catalog }
        )
        {
            return null;
        }

        var key = opening.Key;
        if (
            (key.At is { } at ? catalog.FindFile(at) : catalog.Entry(key.Id ?? 0))
            is not { Entry.Kind: ArchiveEntryKind.File } file
        )
        {
            return null;
        }

        return key.Name is null || string.Equals(file.Name, key.Name, StringComparison.Ordinal) ? file : null;
    }

    /// <summary>
    /// The steps of <see cref="OpenEntryAsync"/> once the entry is found: each check answers why it isn't opened, or
    /// null to go on.
    /// </summary>
    private sealed class EntryOpener(string full, string canonical, ArchiveOptions settings)
    {
        public OpenedEntry Refused(Results<FileStreamHttpResult, NotFound, ForbidHttpResult, ProblemHttpResult> refused)
        {
            return new(refused, null, null, full, canonical);
        }

        /// <summary>Claiming far more than its packed size: a hostile archive (422).</summary>
        public OpenedEntry? Hostile(ArchiveEntry entry)
        {
            // Per-entry packed sizes exist only where the format keeps them (zip, non-solid): elsewhere the declared
            // size holds.
            if (entry.Packed <= 0 || entry.Size / entry.Packed <= settings.MaxCompressionRatio)
                return null;
            return Problem(
                "This entry claims to be far larger than its packed data: the archive looks hostile.",
                StatusCodes.Status422UnprocessableEntity,
                UnreadableType
            );
        }

        /// <summary>A stored, unencrypted zip entry as a slice of the archive; null when it isn't one.</summary>
        public OpenedEntry? TryStored(ArchiveFormat format, ArchiveFile file, bool stored)
        {
            if (!stored || file.Entry.Encrypted)
                return null;
            try
            {
                return ArchiveReader.OpenStored(full, format, file.Entry) is { } slice ? Opened(slice, file) : null;
            }
            catch (ArchiveException error)
            {
                return Problem(error.Message, StatusCodes.Status422UnprocessableEntity, UnreadableType);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return InUse();
            }
        }

        /// <summary>Larger than <paramref name="maxSize"/> (413), or encrypted without a password (403).</summary>
        public OpenedEntry? Refusal(ArchiveEntry entry, long? maxSize, string? password)
        {
            if (maxSize is { } most && entry.Size > most)
            {
                return Problem(
                    $"It is too large to be opened from the archive (more than {most / (1024 * 1024)} MB): "
                        + "download it.",
                    StatusCodes.Status413PayloadTooLarge,
                    TooLargeType
                );
            }

            if (!entry.Encrypted || password is not null)
                return null;
            return Problem(
                "This file is protected by a password: open the archive with it first.",
                StatusCodes.Status403Forbidden,
                WrongPasswordType
            );
        }

        /// <summary>The entry's data, unpacked as it is read and held to its declared size.</summary>
        public OpenedEntry Open(ArchiveFormat format, ArchiveFile file, string? password)
        {
            try
            {
                return Opened(
                    ArchiveReader.OpenEntry(
                        full,
                        format,
                        file.Entry,
                        password,
                        new EntryLimits(
                            settings.MaxSkippedMegabytes * 1024L * 1024,
                            settings.MaxSevenZipListMegabytes * 1024L * 1024
                        )
                    ),
                    file
                );
            }
            catch (ArchiveException error) when (error.TooFar)
            {
                return Problem(error.Message, StatusCodes.Status413PayloadTooLarge, TooLargeType);
            }
            catch (ArchiveException error)
            {
                return Problem(error.Message, StatusCodes.Status422UnprocessableEntity, UnreadableType);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return InUse();
            }
        }

        private OpenedEntry Opened(Stream data, ArchiveFile file) => new(null, data, file, full, canonical);

        private OpenedEntry Problem(string message, int status, string? type = null)
        {
            return Refused(TypedResults.Problem(message, statusCode: status, type: type));
        }

        private OpenedEntry InUse()
        {
            return Problem(
                "The archive can't be read now (in use, or the server may not read it).",
                StatusCodes.Status500InternalServerError
            );
        }
    }
}
