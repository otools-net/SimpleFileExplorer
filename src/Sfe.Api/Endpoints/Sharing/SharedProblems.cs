using Microsoft.AspNetCore.Http.HttpResults;

namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>
/// The answers that the guests of public shares get when something is refused: fixed sentences that tell no path, no
/// version and no reason that a stranger shouldn't know. Unknown, ended, expired, paused, hidden and missing are one
/// answer (<see cref="Gone"/>).
/// </summary>
internal static class SharedProblems
{
    /// <summary>404 <c>share-gone</c>: the share answers nothing, or not what was asked.</summary>
    public static ProblemHttpResult Gone() =>
        TypedResults.Problem(
            "Nothing was found at this link. The link may have ended, or its owner may have stopped sharing it.",
            statusCode: StatusCodes.Status404NotFound,
            type: ProblemTypes.ShareGone
        );

    /// <summary>403 <c>wrong-password</c>: the share's password is wrong.</summary>
    public static ProblemHttpResult WrongPassword() =>
        TypedResults.Problem(
            "The password is wrong.",
            statusCode: StatusCodes.Status403Forbidden,
            type: ProblemTypes.WrongPassword
        );

    /// <summary>429: this address tried too many wrong links or passwords.</summary>
    public static ProblemHttpResult Throttled() =>
        TypedResults.Problem(
            "Too many wrong tries came from your network. Wait a few minutes, then try again.",
            statusCode: StatusCodes.Status429TooManyRequests
        );

    /// <summary>403 <c>downloads-off</c>: the owner doesn't let guests download.</summary>
    public static ProblemHttpResult DownloadsOff() =>
        TypedResults.Problem(
            "The owner of this link doesn't allow downloads. You can still view the files.",
            statusCode: StatusCodes.Status403Forbidden,
            type: ProblemTypes.DownloadsOff
        );

    /// <summary>410 <c>download-limit</c>: the share's downloads are used up.</summary>
    public static ProblemHttpResult DownloadLimit() =>
        TypedResults.Problem(
            "This link allows no more downloads, because its owner set a limit and it has been reached. You can "
                + "still view the files.",
            statusCode: StatusCodes.Status410Gone,
            type: ProblemTypes.DownloadLimit
        );

    /// <summary>429: too many files or zips of the share, or of this address, are being sent.</summary>
    public static ProblemHttpResult Busy() =>
        TypedResults.Problem(
            "Too many downloads from this link are running at the moment. Wait until one of them ends, then try "
                + "again.",
            statusCode: StatusCodes.Status429TooManyRequests
        );

    /// <summary>429: too many files are being sent through this drop link at the moment.</summary>
    public static ProblemHttpResult DropBusy() =>
        TypedResults.Problem(
            "Too many files are being sent through this link at the moment. Wait a little, then try again.",
            statusCode: StatusCodes.Status429TooManyRequests
        );

    /// <summary>409 <c>drop-full</c>: the drop link has received all that its owner allows.</summary>
    public static ProblemHttpResult DropFull() =>
        TypedResults.Problem(
            "This link can't take this file: it has received as much as its owner allows. Ask the owner for more "
                + "room, or send a smaller file.",
            statusCode: StatusCodes.Status409Conflict,
            type: ProblemTypes.DropFull
        );

    /// <summary>A file refused by a drop link, with the sentence written for it (no path of the library).</summary>
    public static ProblemHttpResult DropRefused(int status, string message, string? type = null) =>
        TypedResults.Problem(message, statusCode: status, type: type);

    /// <summary>400: the zip would pass the space's largest size.</summary>
    public static ProblemHttpResult TooLarge(long maxBytes) =>
        TypedResults.Problem(
            $"These files are too large for one zip: a zip can hold at most {maxBytes / 1024 / 1024:N0} MB here. "
                + "Download fewer files at once.",
            statusCode: StatusCodes.Status400BadRequest
        );
}
