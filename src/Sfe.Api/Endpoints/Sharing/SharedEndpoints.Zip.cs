using Microsoft.AspNetCore.Http.HttpResults;
using Otools.Net.Sfe.Api.Endpoints.ArchiveFiles;
using Otools.Net.Sfe.Api.Security.RateLimits;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files.FileChanges;
using Otools.Net.Sfe.Core.Files.ZipArchives;

namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>A share, or a folder of it, as one zip (route of <see cref="SharedEndpoints"/>).</summary>
public static partial class SharedEndpoints
{
    private static async Task<Results<EmptyHttpResult, ProblemHttpResult>> ZipAsync(
        [AsParameters] SharedServices services,
        long id,
        string? path = null
    )
    {
        var (gate, guests, gates, logger, context) = services;
        if (await gate.PassedAsync(context, id) is not { } scope)
            return SharedProblems.Gone();
        // A collection's zip leaves out what can't be downloaded: a view-only link would leave it empty.
        if (scope.Share.IsCollection && !scope.Share.AllowDownload)
            return SharedProblems.DownloadsOff();
        if (await ZipItemsAsync(scope, path, context.RequestAborted) is not { } chosen)
            return SharedProblems.Gone();
        if (chosen.Count == 0 || !chosen.All(scope.MayDownload))
            return chosen.Count == 0 ? SharedProblems.Gone() : SharedProblems.DownloadsOff();

        var archives = scope.Library.GetRequiredService<Archives>();
        var access = new SharedArchiveAccess(scope, chosen);
        var planned = archives.Plan([.. chosen.Select(place => place.Relative)], access);
        if (planned.Status != FileOperationStatus.Done)
        {
            return planned.Status == FileOperationStatus.Forbidden
                ? SharedProblems.DownloadsOff()
                : SharedProblems.Gone();
        }

        var plan = planned.Plan!;
        if (archives.MaxBytes > 0 && await archives.IndexedSizeAsync(plan, context.RequestAborted) > archives.MaxBytes)
            return SharedProblems.TooLarge(archives.MaxBytes);

        using var byAddress = await gates.EnterAsync(
            $"zip:{AddressKeys.Of(context)}",
            SharedLimits.ZipsPerAddress,
            NoWait,
            context.RequestAborted
        );
        using var byShare = byAddress is null
            ? null
            : await gates.EnterAsync($"zip-share:{id}", SharedLimits.ZipsPerShare, NoWait, context.RequestAborted);
        if (byShare is null)
            return SharedProblems.Busy();
        if (!await guests.TryCountDownloadAsync(id, context.RequestAborted))
            return SharedProblems.DownloadLimit();

        ArchiveEndpoints.PrepareZipResponse(context, ZipName(scope, path, plan));
        await SendAsync(context, archives, plan, access, logger);
        return TypedResults.Empty;
    }

    /// <summary>
    /// What the zip holds: the whole share without a path (its items still given; a collection's files that guests may
    /// download), else the place the path names; null when the share doesn't give it.
    /// </summary>
    private static async Task<List<SharedPlace>?> ZipItemsAsync(
        SharedScope scope,
        string? path,
        CancellationToken cancellationToken
    )
    {
        if (!string.IsNullOrEmpty(path?.Trim('/')))
            return await scope.ResolveAsync(path, cancellationToken) is { } place ? [place] : null;
        if (scope.Share.IsCollection)
            return await SharedCollections.DownloadablePlacesAsync(scope, cancellationToken);
        if (scope.Share.Kind != PublicShareKind.Items)
            return scope.Target(out _) is { } target ? [target] : null;
        return [.. scope.Share.Items.Select(scope.Item).OfType<SharedPlace>()];
    }

    /// <summary>The zip's name: the share's title for the whole share, else what the plan names.</summary>
    private static string ZipName(SharedScope scope, string? path, ArchivePlan plan)
    {
        if (!string.IsNullOrEmpty(path?.Trim('/')))
            return plan.FileName;
        var label = string.Concat(
                (scope.Share.Label ?? scope.Collection?.Name ?? string.Empty).Select(c =>
                    Path.GetInvalidFileNameChars().Contains(c) ? '_' : c
                )
            )
            .Trim();
        if (label.Length > 0)
            return label + ".zip";
        return scope.Share.Kind == PublicShareKind.Items ? "Shared files.zip" : plan.FileName;
    }

    /// <summary>
    /// The zip written into the response; a failure half-way cuts the connection (the download fails).
    /// </summary>
    private static async Task SendAsync(
        HttpContext context,
        Archives archives,
        ArchivePlan plan,
        SharedArchiveAccess access,
        ILogger logger
    )
    {
        try
        {
            await ArchiveEndpoints.SendZipAsync(context, archives, plan, access);
        }
        catch (OperationCanceledException)
        {
            // The guest stopped the download.
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Public shares: a zip of {Name} stopped", plan.FileName);
            context.Abort();
        }
    }
}
