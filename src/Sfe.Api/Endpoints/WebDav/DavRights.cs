using Otools.Net.Sfe.Api.Security.BearerAccess;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Files.TrashBin;
using Otools.Net.Sfe.Core.Logs;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>
/// The rights of the network drive's writes, at each path as the folder rules are now, as the web app checks them
/// (agents/docs/features/webdav-server.md, §3); a refusal answered 403 with a sentence and logged as a security
/// warning.
/// </summary>
internal static class DavRights
{
    /// <summary>The right that deletes in the space: to the trash, or for good when the space deletes so.</summary>
    public static string DeleteRight(DavRequest request) =>
        request.Get<Trash>().AlwaysPermanent ? Rights.DeletePermanently : Rights.DeleteFiles;

    /// <summary>
    /// <paramref name="right"/> at <paramref name="place"/>, at its folder <paramref name="parent"/>, and, for a
    /// folder, everywhere below it (nobody takes away what they may not change).
    /// </summary>
    public static bool Throughout(DavRequest request, DavPlace place, DavPlace parent, string right)
    {
        var access = request.Space.State.Access;
        return place.Access.Has(right)
            && parent.Access.Has(right)
            && (!place.IsFolder || access.FolderPolicy.AllowsThroughout(place.Relative, right, access.Rights));
    }

    /// <summary>The request may remove <paramref name="place"/> from its folder (delete it, or replace it).</summary>
    public static bool MayRemove(DavRequest request, DavPlace place, DavPlace parent) =>
        Throughout(request, place, parent, DeleteRight(request));

    /// <summary>403: the request may not do <paramref name="what"/> (“write this file”) here; logged.</summary>
    public static Task RefuseAsync(DavRequest request, string what)
    {
        request.Services.Logger.LogSecurityWarning(
            "WebDAV {Method} refused to {User} from {Address} in the space {Space}: may not {What} at {Path}",
            request.Method,
            BearerTokens.Describe(request.Context, request.Space.State.User?.UserName),
            request.Context.Connection.RemoteIpAddress,
            request.Space.Tenant.Slug,
            what,
            string.Join('/', request.Segments)
        );
        return DavAnswers.TextAsync(
            request.Context,
            StatusCodes.Status403Forbidden,
            $"You may not {what} here. An administrator of the space can give you the right to do so."
        );
    }
}
