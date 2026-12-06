namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// The network drive's writes (agents/docs/features/webdav-server.md, §3 and §4): each method's handler, after what
/// every write shares: never the space's top; LOCK and UNLOCK; Finder's own files answered without writing when the
/// space throws them away; the <c>If</c> header and the locks (<see cref="DavLockCheck"/>). Each goes through the web
/// app's services (index, trash, versions, change feed) with its rights checked at each path; the access token's
/// audit line says what was done. An item deleted or moved away leaves its locks behind.
/// </summary>
internal static class DavWrites
{
    /// <summary>Said of a write at the server's root, <c>/dav/</c>, which only lists the spaces.</summary>
    public const string RootRefusal =
        "Nothing can be changed here: this address only lists the spaces. Open a space's folder to change its files.";

    /// <summary>Answers a write in a space.</summary>
    public static async Task HandleAsync(DavRequest request)
    {
        var method = request.Method;
        if (request.Segments.Count == 0)
            await TopAsync(request);
        else if (DavMethods.Is(method, DavMethods.Lock))
            await DavLockMethod.HandleAsync(request);
        else if (DavMethods.Is(method, DavMethods.Unlock))
            await DavUnlock.HandleAsync(request);
        else if (DavMacFiles.Discards(request.Space, request.Segments[^1]))
            await DavMacFiles.AnswerAsync(request.Context);
        else if (await DavLockCheck.PassesAsync(request))
            await ChangeAsync(request);
    }

    /// <summary>The write itself; the locks of an item deleted or moved away dropped once it is done.</summary>
    private static async Task ChangeAsync(DavRequest request)
    {
        await MethodAsync(request);
        var method = request.Method;
        var removed = HttpMethods.IsDelete(method) || DavMethods.Is(method, DavMethods.Move);
        if (removed && request.Context.Response.StatusCode is >= 200 and < 300)
        {
            request
                .Context.RequestServices.GetRequiredService<DavLocks>()
                .ForgetAt(request.Space.Tenant.Id, DavLockPaths.Of(request.Segments));
        }
    }

    private static Task MethodAsync(DavRequest request)
    {
        var method = request.Method;
        if (HttpMethods.IsPut(method))
            return DavPut.HandleAsync(request);
        if (HttpMethods.IsDelete(method))
            return DavDelete.HandleAsync(request);
        if (DavMethods.Is(method, DavMethods.Mkcol))
            return DavMkcol.HandleAsync(request);
        if (DavMethods.Is(method, DavMethods.Proppatch))
            return DavProppatch.HandleAsync(request);
        return DavTransfers.HandleAsync(request);
    }

    /// <summary>
    /// The space's top folder: there already (MKCOL 405), never replaced, moved, deleted or locked (403): one client
    /// would otherwise hold the whole space.
    /// </summary>
    private static Task TopAsync(DavRequest request)
    {
        var context = request.Context;
        if (DavMethods.Is(request.Method, DavMethods.Mkcol))
            return DavAnswers.TextAsync(context, StatusCodes.Status405MethodNotAllowed, "This folder is already here.");
        if (DavMethods.Is(request.Method, DavMethods.Proppatch))
            return DavProppatch.HandleAsync(request);
        return DavAnswers.TextAsync(
            request.Context,
            StatusCodes.Status403Forbidden,
            "The space's top folder can't be replaced, moved or deleted."
        );
    }
}
