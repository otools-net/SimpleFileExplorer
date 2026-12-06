using System.Buffers;
using System.IO.Pipelines;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Net.Http.Headers;
using Otools.Net.Sfe.Api.Security.JobChecks;
using Otools.Net.Sfe.Api.Security.PlayerLinks;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.ZipArchives;

namespace Otools.Net.Sfe.Api.Endpoints.ArchiveFiles;

/// <summary>
/// Several files, or folders with everything in them, downloaded as one zip (agents/docs/features/archives.md): the
/// page names them, then the browser downloads the zip, written while it is sent.
/// </summary>
public static class ArchiveEndpoints
{
    private static readonly string CreateArchiveDescription = $"""
        At most {Archives.MaxItems:N0} items. Each must be seen, openable and downloadable; a folder brings
        everything in it. The link works once, for the caller, within {ArchiveLinks.Lifetime.TotalMinutes:N0}
        minutes. 429 when the caller already downloads {ArchiveLinks.MaxPerCaller} zips; 400 when the space's
        `Files:MaxArchiveMegabytes` is smaller than what the index knows of them.
        """;

    private static readonly string DownloadArchiveDescription = $"""
        Written while it is sent (no size known in advance). Links are not followed; folders the caller doesn't
        see are left out; links, unreadable files and folders the caller may not download are listed in
        “{Archives.LeftOutEntry}” inside the zip. A zip passing `Files:MaxArchiveMegabytes` (the index was
        behind) is cut off: the download fails.
        """;

    /// <summary>Maps the archive routes (<c>/files/archive</c>…).</summary>
    public static RouteGroupBuilder MapArchiveEndpoints(this RouteGroupBuilder api)
    {
        var archive = api.MapGroup("/files/archive").WithTags("Files");

        archive
            .MapPost("", Create)
            .RequireRight(Rights.Download)
            .FolderScoped("files.view and files.download at each item")
            .WithName("CreateArchive")
            .WithSummary("Names the files and folders of a zip; answers the link that downloads it.")
            .WithDescription(CreateArchiveDescription);
        archive
            .MapGet("/{token:regex(^[0-9a-f]{{48}}$)}", DownloadAsync)
            .RequireRight(Rights.Download)
            .FolderScoped(
                "files.view and files.download at each item again, and at each folder of the zip as it is written"
            )
            .WithName("DownloadArchive")
            .WithSummary("Downloads a zip named by CreateArchive (once).")
            .WithDescription(DownloadArchiveDescription);
        return api;
    }

    private static async Task<
        Results<Ok<ArchiveLink>, NotFound, ForbidHttpResult, ProblemHttpResult, ValidationProblem>
    > Create(
        [AsParameters] ArchiveServices services,
        HttpContext context,
        ArchiveRequest request,
        CancellationToken cancellationToken
    )
    {
        var (archives, links, paths, serverFiles, work, current, _) = services;
        var state = await current.GetAsync();
        var result = archives.Plan(request.Paths, new ArchiveAccess(state, paths, serverFiles, work));
        switch (result.Status)
        {
            case FileOperationStatus.Invalid:
                return TypedResults.ValidationProblem(
                    new Dictionary<string, string[]> { ["paths"] = [result.Message!] }
                );
            case FileOperationStatus.NotFound:
                return TypedResults.NotFound();
            case FileOperationStatus.Forbidden:
                return TypedResults.Forbid();
        }

        var caller = RequestLimits.Caller(context);
        if (!links.HasRoom(caller))
        {
            return TypedResults.Problem(
                $"You are already downloading {ArchiveLinks.MaxPerCaller} zips: wait for one to finish.",
                statusCode: StatusCodes.Status429TooManyRequests
            );
        }

        var plan = result.Plan!;
        if (
            archives.MaxBytes > 0
            && await archives.IndexedSizeAsync(plan, cancellationToken) is var size
            && size > archives.MaxBytes
        )
        {
            return TypedResults.Problem(
                $"This is {size / 1024 / 1024:N0} MB: a zip may hold at most {archives.MaxBytes / 1024 / 1024:N0} MB "
                    + $"here. Choose fewer files.",
                statusCode: StatusCodes.Status400BadRequest
            );
        }

        var token = links.Add(state.TenantId, caller, [.. plan.Items.Select(item => item.Path)]);
        return TypedResults.Ok(new ArchiveLink(ApiRoutes.Link($"files/archive/{token}"), plan.FileName));
    }

    private static async Task<Results<EmptyHttpResult, NotFound, ForbidHttpResult, ProblemHttpResult>> DownloadAsync(
        [AsParameters] ArchiveServices services,
        HttpContext context,
        string token
    )
    {
        var (archives, links, paths, serverFiles, work, current, logger) = services;
        var state = await current.GetAsync();
        var caller = RequestLimits.Caller(context);
        if (links.Take(token, state.TenantId, caller) is not { } pending)
            return TypedResults.NotFound();
        // Checked again: rights and folders may have changed since the link was made.
        var access = new ArchiveAccess(state, paths, serverFiles, work);
        var result = archives.Plan(pending.Paths, access);
        if (result.Status != FileOperationStatus.Done)
            return result.Status == FileOperationStatus.Forbidden ? TypedResults.Forbid() : TypedResults.NotFound();
        using var running = links.TryBegin(caller);
        if (running is null)
        {
            return TypedResults.Problem(
                $"You are already downloading {ArchiveLinks.MaxPerCaller} zips: wait for one to finish.",
                statusCode: StatusCodes.Status429TooManyRequests
            );
        }

        var plan = result.Plan!;
        PrepareZipResponse(context, plan.FileName);
        var who = state.User is { } user ? user.DisplayName ?? user.UserName : "A visitor";
        try
        {
            var summary = await SendZipAsync(context, archives, plan, access);
            logger.LogInformation(
                "{Account} downloaded {Name}: {Files} files, {Bytes:N0} bytes, {LeftOut} left out",
                who,
                plan.FileName,
                summary.Files,
                summary.Bytes,
                summary.LeftOut.Count
            );
        }
        catch (OperationCanceledException)
        {
            logger.LogInformation("{Account} stopped downloading {Name}", who, plan.FileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The headers are gone: cut the connection, so that the browser says the download failed instead of keeping
            // half a zip.
            logger.LogWarning(ex, "The zip {Name} of {Account} stopped", plan.FileName, who);
            context.Abort();
        }
        return TypedResults.Empty;
    }

    /// <summary>The headers of a zip downloaded as it is written: never buffered, never cached.</summary>
    internal static void PrepareZipResponse(HttpContext context, string fileName)
    {
        var response = context.Response;
        context.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();
        response.ContentType = "application/zip";
        var disposition = new ContentDispositionHeaderValue("attachment");
        disposition.SetHttpFileName(fileName);
        response.Headers.ContentDisposition = disposition.ToString();
        response.Headers.CacheControl = "no-store";
    }

    /// <summary>The zip written into the response as its files are read; what it held.</summary>
    internal static async Task<ArchiveSummary> SendZipAsync(
        HttpContext context,
        Archives archives,
        ArchivePlan plan,
        IArchiveAccess access
    )
    {
        var response = context.Response;
        var cancellationToken = context.RequestAborted;
        await response.StartAsync(cancellationToken);
        var summary = await archives.WriteAsync(
            plan,
            new ResponseStream(response.BodyWriter, cancellationToken),
            access,
            cancellationToken
        );
        await response.BodyWriter.FlushAsync(cancellationToken);
        return summary;
    }

    /// <summary>
    /// The response as a stream for the zip, which writes small parts (headers, the directory) synchronously: those are
    /// kept in the response's buffer and sent with the next asynchronous write (the server refuses synchronous writes).
    /// A write or flush given no token of its own stops with the request (<paramref name="requestAborted"/>).
    /// </summary>
    internal sealed class ResponseStream(PipeWriter writer, CancellationToken requestAborted) : Stream
    {
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count) => writer.Write(buffer.AsSpan(offset, count));

        public override void Write(ReadOnlySpan<byte> buffer) => writer.Write(buffer);

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override async ValueTask WriteAsync(
            ReadOnlyMemory<byte> buffer,
            CancellationToken cancellationToken = default
        )
        {
            writer.Write(buffer.Span);
            var result = await writer.FlushAsync(cancellationToken.CanBeCanceled ? cancellationToken : requestAborted);
            if (result.IsCanceled || result.IsCompleted)
                throw new OperationCanceledException(cancellationToken);
        }

        public override void Flush() { }

        public override async Task FlushAsync(CancellationToken cancellationToken) =>
            await writer.FlushAsync(cancellationToken.CanBeCanceled ? cancellationToken : requestAborted);

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
