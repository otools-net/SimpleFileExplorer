using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Otools.Net.Sfe.Api.Endpoints.WebDav;

namespace Otools.Net.Sfe.Tests.NetworkDrive;

/// <summary>
/// How a WebDAV address is read (<see cref="DavTarget"/>): from the request line as the client wrote it, decoded once
/// per segment, never a way up nor a hidden separator; behind a virtual directory too.
/// </summary>
[TestClass]
public sealed class DavTargetTests
{
    [TestMethod]
    [DataRow("/dav", null, "")]
    [DataRow("/dav/", null, "")]
    [DataRow("/dav/home", "home", "")]
    [DataRow("/dav/home/", "home", "")]
    [DataRow("/DAV/home/Photos/a%20b.jpg", "home", "Photos/a b.jpg")]
    [DataRow("/dav/home/100%25_done%5B1%5D.txt", "home", "100%_done[1].txt")]
    [DataRow("/dav/home/%252e%252e/x", "home", "%2e%2e/x")]
    [DataRow("/dav/home/%D0%A0%D1%83%D1%81/?q=1", "home", "Рус")]
    public void AnAddressNamesASpaceAndAPath(string raw, string? slug, string relative)
    {
        var target = DavTarget.Of(Context(raw));

        Assert.IsNotNull(target, raw);
        Assert.AreEqual(slug, target.Slug);
        Assert.AreEqual(relative, target.Relative);
    }

    [TestMethod]
    [DataRow("/dav/home/a/../b")]
    [DataRow("/dav/home/a/%2e%2e/b")]
    [DataRow("/dav/home/./b")]
    [DataRow("/dav/home/a//b")]
    [DataRow("/dav/home/a%2fb")]
    [DataRow("/dav/home/a%5Cb")]
    [DataRow("/dav/home/a%00b")]
    [DataRow("/dav/%2e%2e/")]
    [DataRow("/other/dav/home")]
    public void AnAddressThatClimbsOrHidesASeparatorNamesNothing(string raw) =>
        Assert.IsNull(DavTarget.Of(Context(raw)), raw);

    [TestMethod]
    public void AVirtualDirectoryComesFirst()
    {
        var context = Context("/sfe/dav/home/a.jpg");
        context.Request.PathBase = "/sfe";

        Assert.AreEqual("a.jpg", DavTarget.Of(context)!.Relative);
    }

    private static DefaultHttpContext Context(string raw)
    {
        var context = new DefaultHttpContext();
        context.Features.Get<IHttpRequestFeature>()!.RawTarget = raw;
        return context;
    }
}
