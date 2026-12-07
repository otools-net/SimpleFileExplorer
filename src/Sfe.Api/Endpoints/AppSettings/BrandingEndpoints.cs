using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using Otools.Net.Sfe.Api.Security.ExposureChecks;
using Otools.Net.Sfe.Api.Security.RightChecks;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Branding;

namespace Otools.Net.Sfe.Api.Endpoints.AppSettings;

/// <summary>
/// The server's name, accent colour, logo and sign-in picture (agents/docs/features/branding.md). The name and colour
/// are server settings (<c>branding.*</c>, saved through <c>PATCH api/settings</c>); the pictures are sent here. Reads
/// are anonymous: the sign-in page shows them, and every page links the colour's style sheet
/// (<see cref="StyleSheetPath"/>).
/// </summary>
public static class BrandingEndpoints
{
    private static readonly string PutDescription = $"""
        The body is the picture itself: PNG, JPEG or WebP, recognised by its first bytes (SVG is refused). A logo
        has {BrandingImageCheck.MaxLogoBytes / (1024 * 1024)} MB and {BrandingImageCheck.MaxLogoPixels:N0} pixels
        at most, a background {BrandingImageCheck.MaxBackgroundBytes / (1024 * 1024)} MB and
        {BrandingImageCheck.MaxBackgroundPixels:N0} pixels; no side above {BrandingImageCheck.MaxSide}. 400 with
        the reason otherwise. Answers the branding with the new link.
        """;

    /// <summary>Maps the branding routes (<c>/branding</c>…).</summary>
    public static RouteGroupBuilder MapBrandingEndpoints(this RouteGroupBuilder api)
    {
        var branding = api.MapGroup("/" + ApiRoutes.Branding).WithTags("Branding");

        branding
            .MapGet("/", ([AsParameters] BrandingSources sources) => TypedResults.Ok(sources.View()))
            .AllowAnonymous()
            .WithName("GetBranding")
            .WithSummary("The server's name, accent colour and the links of its pictures.");

        MapPicture(branding, BrandingImageKind.Logo, "Logo", "logo");
        MapPicture(branding, BrandingImageKind.Background, "Background", "sign-in page's picture");
        return api;
    }

    /// <summary>
    /// The style sheet of the accent colour (<see cref="StyleSheetPath"/>), beside the client's files rather than under
    /// the API: every page links it, the page of a public share included (which calls only the guests' routes), the
    /// request guard never sees it, and the installed app's worker keeps it for offline starts as the other top-level
    /// style sheets. Not in the OpenAPI document: a file of the web client, not a route of the API.
    /// </summary>
    public static void MapBrandingStyleSheet(this IEndpointRouteBuilder app) =>
        app.MapGet(StyleSheetPath, StyleSheet).AllowAnonymous().ExcludeFromDescription();

    /// <summary>Where the accent's style sheet is, relative to the app's root (<c>index.html</c> links it).</summary>
    public const string StyleSheetPath = "/branding.css";

    private static void MapPicture(RouteGroupBuilder branding, BrandingImageKind kind, string name, string what)
    {
        var path = "/" + kind.ToString().ToLowerInvariant();
        branding
            .MapGet(path, (HttpContext context, BrandingImages images, string? v) => Picture(context, images, kind, v))
            .AllowAnonymous()
            .WithName($"GetBranding{name}")
            .WithSummary($"The {what}; 404 without one.");

        branding
            .MapPut(
                path,
                (HttpRequest request, [AsParameters] BrandingSources sources, CancellationToken cancellationToken) =>
                    SaveAsync(request, sources, kind, cancellationToken)
            )
            .RequireRight(Rights.ServerSettings)
            .WithMetadata(new RequestSizeLimitAttribute(BrandingImageCheck.MaxBytes(kind) + 1))
            .WithName($"SetBranding{name}")
            .WithSummary($"Replaces the {what}.")
            .WithDescription(PutDescription);

        branding
            .MapDelete(path, ([AsParameters] BrandingSources sources) => Remove(sources, kind))
            .RequireRight(Rights.ServerSettings)
            .WithName($"RemoveBranding{name}")
            .WithSummary($"Removes the {what}: SFE's own shows again.");
    }

    private static FileContentHttpResult StyleSheet(HttpContext context, [AsParameters] BrandingSources sources)
    {
        var css = BrandingStyleSheet.Of(sources.View().Accent);
        // Asked again at every page load (a 304 when unchanged): a colour changed shows at the next one.
        context.Response.Headers.CacheControl = "no-cache";
        return TypedResults.File(
            System.Text.Encoding.UTF8.GetBytes(css),
            "text/css; charset=utf-8",
            entityTag: new EntityTagHeaderValue($"\"{BrandingStyleSheet.VersionOf(css)}\"")
        );
    }

    private static Results<PhysicalFileHttpResult, NotFound> Picture(
        HttpContext context,
        BrandingImages images,
        BrandingImageKind kind,
        string? version
    )
    {
        if (images.Find(kind) is not { } image)
            return TypedResults.NotFound();
        var headers = context.Response.Headers;
        // The link names the version: kept for good. Without it, or an older one, asked again each time.
        headers.CacheControl = version == image.Version ? "public, max-age=31536000, immutable" : "no-cache";
        // Shown by <img> and CSS only: opened alone, it runs nothing and reaches nothing.
        headers.ContentSecurityPolicy = SecurityHeaders.FilePolicy;
        return TypedResults.PhysicalFile(
            image.Path,
            image.Format.ContentType,
            lastModified: image.Modified,
            entityTag: new EntityTagHeaderValue($"\"{image.Version}\"")
        );
    }

    private static async Task<Results<Ok<BrandingView>, ValidationProblem>> SaveAsync(
        HttpRequest request,
        BrandingSources sources,
        BrandingImageKind kind,
        CancellationToken cancellationToken
    )
    {
        var content = await ReadBodyAsync(request, BrandingImageCheck.MaxBytes(kind) + 1, cancellationToken);
        var problem = await sources.Images.SaveAsync(kind, content, cancellationToken);
        if (problem is not null)
        {
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { [kind.ToString().ToLowerInvariant()] = [problem] }
            );
        }

        return TypedResults.Ok(sources.View());
    }

    private static Ok<BrandingView> Remove(BrandingSources sources, BrandingImageKind kind)
    {
        sources.Images.Remove(kind);
        return TypedResults.Ok(sources.View());
    }

    /// <summary>The body, up to <paramref name="limit"/> bytes (the check says "too large" past its own).</summary>
    private static async Task<byte[]> ReadBodyAsync(HttpRequest request, int limit, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while (buffer.Length < limit && (read = await request.Body.ReadAsync(chunk, cancellationToken)) > 0)
            buffer.Write(chunk, 0, (int)Math.Min(read, limit - buffer.Length));
        return buffer.ToArray();
    }
}
