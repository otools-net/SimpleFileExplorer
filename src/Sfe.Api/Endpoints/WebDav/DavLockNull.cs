using Otools.Net.Sfe.Core.Files.StreamedWrites;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// The empty file a LOCK of a name not there makes (RFC 4918, §9.10.4, which replaced the lock-null resources of RFC
/// 2518): written and indexed as a PUT of nothing would be, so every client and web tab sees it at once.
/// </summary>
internal static class DavLockNull
{
    /// <summary>Makes the empty file at <paramref name="slot"/>; false once a refusal was answered.</summary>
    public static async Task<bool> CreateAsync(DavRequest request, DavSlot slot)
    {
        var files = request.Get<StreamedFiles>();
        var (begun, file) = await files.BeginAsync(slot.Parent.Relative, slot.Name, 0, request.Aborted);
        if (file is null)
        {
            await DavPut.RefusedAsync(request, begun);
            return false;
        }
        await using (file)
        {
            var written = await files.WriteAsync(file, Stream.Null, request.Aborted);
            if (written != StreamedStatus.Done)
            {
                await DavPut.RefusedAsync(request, written);
                return false;
            }
            var placing = request.Get<StreamedPlacing>();
            var (status, _) = await DavScans.RetryAsync(
                () =>
                    placing.PlaceAsync(
                        file,
                        new StreamedPlace(request.Actor, false, false, null),
                        CancellationToken.None
                    ),
                placed => placed.Status == StreamedStatus.ScanRunning,
                request.Aborted
            );
            if (status == StreamedStatus.Done)
                return true;
            await DavPut.RefusedAsync(request, status);
            return false;
        }
    }
}
