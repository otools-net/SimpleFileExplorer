using System.Globalization;
using System.Net;
using System.Xml.Linq;

namespace Otools.Net.Sfe.Core.Connections.S3;

/// <summary>
/// <c>ListObjectsV2</c>: a page of at most <see cref="PageSize"/> keys under a prefix, with or without the <c>/</c>
/// delimiter, continued by the service's own token (it goes on after the last key handed out, so items deleted
/// between two pages move nothing). Keys are asked URL-encoded (<c>encoding-type=url</c>), so a name holding a
/// character XML can't carry is still read; decoded only when the answer says it encoded them.
/// </summary>
internal static class S3Listings
{
    /// <summary>Keys per page: the most S3 hands out at once.</summary>
    public const int PageSize = 1000;

    /// <summary>A page of the keys under <paramref name="prefix"/>.</summary>
    /// <param name="api">Sends the request.</param>
    /// <param name="prefix">The keys' start (a folder's ends in <c>/</c>; empty: the whole bucket).</param>
    /// <param name="folders">Stops at the next <c>/</c>: the folder's own items and its folders.</param>
    /// <param name="token">The previous page's <see cref="S3ListPage.Next"/>; null for the first.</param>
    /// <param name="cancellationToken">Ends the wait.</param>
    public static Task<S3ListPage> ListAsync(
        S3Api api,
        string prefix,
        bool folders,
        string? token,
        CancellationToken cancellationToken
    ) => PageAsync(api, QueryOf(prefix, folders, token, PageSize), cancellationToken);

    /// <summary>Whether anything is under <paramref name="prefix"/> (a folder, by its marker or its items).</summary>
    public static async Task<bool> AnyAsync(S3Api api, string prefix, CancellationToken cancellationToken)
    {
        var page = await PageAsync(api, QueryOf(prefix, false, null, 1), cancellationToken);
        return page.Objects.Count > 0 || page.Prefixes.Count > 0;
    }

    /// <summary>The query of a page: <paramref name="size"/> keys at most (up to <see cref="PageSize"/>).</summary>
    private static Dictionary<string, string> QueryOf(string prefix, bool folders, string? token, int size)
    {
        var query = new Dictionary<string, string>
        {
            ["list-type"] = "2",
            ["prefix"] = prefix,
            ["max-keys"] = size.ToString(CultureInfo.InvariantCulture),
            ["encoding-type"] = "url",
        };
        if (folders)
            query["delimiter"] = "/";
        if (token is not null)
            query["continuation-token"] = token;
        return query;
    }

    private static async Task<S3ListPage> PageAsync(
        S3Api api,
        Dictionary<string, string> query,
        CancellationToken cancellationToken
    )
    {
        using var response = await api.SendAsync(HttpMethod.Get, api.AddressOf("", query), cancellationToken);
        return Read(await S3Api.XmlOfAsync(response, cancellationToken));
    }

    /// <summary>A <c>ListBucketResult</c>, whatever namespace the service writes it in.</summary>
    public static S3ListPage Read(XElement result)
    {
        var encoded = Child(result, "EncodingType")?.Value == "url";
        string Key(string? text) => encoded ? WebUtility.UrlDecode(text ?? "") : text ?? "";

        var objects = Children(result, "Contents")
            .Select(c => new S3Object(Key(Child(c, "Key")?.Value), SizeOf(c), DateOf(c)))
            .ToList();
        var prefixes = Children(result, "CommonPrefixes").Select(p => Key(Child(p, "Prefix")?.Value)).ToList();
        var truncated = Child(result, "IsTruncated")?.Value is "true";
        var next = truncated ? Child(result, "NextContinuationToken")?.Value : null;
        return new S3ListPage(objects, prefixes, next is { Length: > 0 } ? next : null);
    }

    private static long SizeOf(XElement content) =>
        long.TryParse(Child(content, "Size")?.Value, CultureInfo.InvariantCulture, out var size) ? size : 0;

    private static DateTime? DateOf(XElement content) =>
        DateTime.TryParse(
            Child(content, "LastModified")?.Value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
            out var date
        )
            ? date
            : null;

    private static XElement? Child(XElement parent, string name) =>
        parent.Elements().FirstOrDefault(e => e.Name.LocalName == name);

    private static IEnumerable<XElement> Children(XElement parent, string name) =>
        parent.Elements().Where(e => e.Name.LocalName == name);
}
