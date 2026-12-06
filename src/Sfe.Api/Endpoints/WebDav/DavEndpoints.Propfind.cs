using Otools.Net.Sfe.Api.Security.RateLimits;

namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>PROPFIND (RFC 4918, §9.1): the request's question, then the answer streamed.</summary>
public static partial class DavEndpoints
{
    private const string DepthHeader = "Depth";

    /// <summary>A PROPFIND's question: what it asks for, and whether a folder's entries come too (depth 1).</summary>
    private sealed record DavQuestion(DavPropfind Ask, bool Deep);

    private static async Task PropfindAsync(HttpContext context, DavServices services, DavFound found)
    {
        if (await QuestionOfAsync(context) is not { } question)
            return;
        var (space, place, href) = found;
        var deep = question.Deep && place.IsFolder;
        using var gate = deep ? await ListingPlaceAsync(context, services) : null;
        if (deep && gate is null)
        {
            await DavAnswers.BusyAsync(context);
            return;
        }
        var quota =
            place.IsFolder && DavQuotas.AreAsked(question.Ask)
                ? await DavQuotas.OfAsync(space, place, services.Quotas, context.RequestAborted)
                : null;
        IEnumerable<DavEntry> entries = [DavEntry.Of(href, place.Info, place.Relative)];
        if (deep)
            entries = entries.Concat(DavListing.Children(space, place, href));
        var locks = new DavLockView(
            context.RequestServices.GetRequiredService<DavLocks>(),
            space.Tenant.Id,
            DavHrefs.Of(context),
            space.Tenant.Slug
        );
        await AnswerAsync(context, services, entries, new DavQuestionFor(question.Ask, quota, locks));
    }

    private static async Task RootPropfindAsync(HttpContext context, DavServices services)
    {
        if (await QuestionOfAsync(context) is not { } question)
            return;
        var hrefs = DavHrefs.Of(context);
        List<DavEntry> entries = [DavEntry.Collection(hrefs.Root, "dav")];
        if (question.Deep)
        {
            var spaces = await services.Spaces.ReachedAsync(context);
            entries.AddRange(spaces.Select(space => DavEntry.Collection(hrefs.Space(space.Slug), space.Slug)));
        }
        await AnswerAsync(context, services, entries, new DavQuestionFor(question.Ask, null, null));
    }

    /// <summary>
    /// The question of the request; null once it answered a refusal: an unknown <c>Depth</c> or an unreadable body
    /// (400), <c>Depth: infinity</c> (403), a body over the limit (413). No <c>Depth</c> counts as 1: RFC 4918 says
    /// infinity, but every client meant to list a folder.
    /// </summary>
    private static async Task<DavQuestion?> QuestionOfAsync(HttpContext context)
    {
        var depth = context.Request.Headers[DepthHeader].ToString().Trim();
        if (depth.Equals("infinity", StringComparison.OrdinalIgnoreCase))
        {
            await DavAnswers.InfiniteDepthAsync(context);
            return null;
        }
        if (depth is not ("" or "0" or "1"))
        {
            await DavAnswers.TextAsync(context, StatusCodes.Status400BadRequest, "The Depth header must be 0 or 1.");
            return null;
        }
        var body = await DavBodies.ReadAsync(context.Request, DavBodies.MaxPropfindBytes, context.RequestAborted);
        if (body is null)
        {
            await DavAnswers.TextAsync(context, StatusCodes.Status413PayloadTooLarge, "The request is too large.");
            return null;
        }
        if (DavBodies.Propfind(body) is not { } ask)
        {
            await DavAnswers.TextAsync(context, StatusCodes.Status400BadRequest, "The request's XML is not valid.");
            return null;
        }
        return new DavQuestion(ask, depth != "0");
    }

    /// <summary>One of the caller's places to list a folder; null when none freed in time.</summary>
    private static Task<IDisposable?> ListingPlaceAsync(HttpContext context, DavServices services) =>
        services.Gates.EnterAsync(
            DavLimits.ListingKey(context),
            DavLimits.ListingsAtOnce,
            DavLimits.ListingWait,
            context.RequestAborted
        );

    /// <summary>207 with the items, sent as they are written; an error halfway is logged.</summary>
    private static async Task AnswerAsync(
        HttpContext context,
        DavServices services,
        IEnumerable<DavEntry> entries,
        DavQuestionFor question
    )
    {
        context.Response.StatusCode = StatusCodes.Status207MultiStatus;
        context.Response.ContentType = "application/xml; charset=utf-8";
        await context.Response.StartAsync(context.RequestAborted);
        var cut = await DavMultiStatus.WriteAsync(context.Response.Body, entries, question, context.RequestAborted);
        if (cut is not null)
        {
            services.Logger.LogWarning(
                cut,
                "A WebDAV listing of {Path} ended early: the disk could not be read further",
                context.Request.Path.Value
            );
        }
    }
}
