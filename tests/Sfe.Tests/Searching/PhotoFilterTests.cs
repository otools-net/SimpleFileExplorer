using Otools.Net.Sfe.Core.Search;

namespace Otools.Net.Sfe.Tests.Searching;

/// <summary>The terms of the photo details as the parser reads them (<see cref="PhotoFilter"/>,
/// <see cref="TakenPeriod"/>).</summary>
[TestClass]
public sealed class PhotoFilterTests
{
    [TestMethod]
    [DataRow("2024", "2024-01-01", "2025-01-01")]
    [DataRow("2024-07", "2024-07-01", "2024-08-01")]
    [DataRow("2024-7", "2024-07-01", "2024-08-01")]
    [DataRow("2024-12", "2024-12-01", "2025-01-01")]
    [DataRow("2024-02-29", "2024-02-29", "2024-03-01")]
    [DataRow("=2024-07-01", "2024-07-01", "2024-07-02")]
    [DataRow("<2024", null, "2024-01-01")]
    [DataRow("<=2024", null, "2025-01-01")]
    [DataRow(">2024-07", "2024-08-01", null)]
    [DataRow(">=2024-07", "2024-07-01", null)]
    [DataRow("2024-07-01..2024-07-31", "2024-07-01", "2024-08-01")]
    [DataRow("2020..2024", "2020-01-01", "2025-01-01")]
    [DataRow("2024-07..2024-07", "2024-07-01", "2024-08-01")]
    public void ADateIsTheWholeYearMonthOrDayAndAnOperatorComparesWithIt(string value, string? from, string? until)
    {
        Assert.IsTrue(TakenPeriod.TryParse(value, out var period), value);

        Assert.AreEqual(from is null ? null : DateTime.Parse(from), period.From, value);
        Assert.AreEqual(until is null ? null : DateTime.Parse(until), period.Until, value);
        Assert.AreNotEqual(DateTimeKind.Utc, period.From?.Kind ?? period.Until?.Kind, "The camera's clock, no zone");
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("July")]
    [DataRow("24")]
    [DataRow("2024-13")]
    [DataRow("2024-00")]
    [DataRow("2023-02-29")]
    [DataRow("2024-07-32")]
    [DataRow("2024-07-01-01")]
    [DataRow("2024/07")]
    [DataRow("9999")]
    [DataRow("0000")]
    [DataRow("..2024")]
    [DataRow("2024..")]
    [DataRow("2024-07..2024-06")]
    [DataRow(">2024..2025")]
    [DataRow("<>2024")]
    [DataRow("٢٠٢٤")]
    public void AMalformedDateIsRefused(string value) => Assert.IsFalse(TakenPeriod.TryParse(value, out _), value);

    [TestMethod]
    public void TheTermsAreReadWithTheirValues()
    {
        Assert.IsTrue(PhotoFilter.TryParse("Camera:\"EOS 5D\"", out var camera));
        Assert.AreEqual(PhotoTerm.Camera, camera.Term);
        Assert.AreEqual("EOS 5D", camera.Camera);

        Assert.IsTrue(PhotoFilter.TryParse("iso:>=3200", out var iso));
        Assert.AreEqual((PhotoTerm.Iso, SizeComparison.GreaterThanOrEqual, 3200), (iso.Term, iso.Comparison, iso.Iso));
        Assert.IsTrue(PhotoFilter.TryParse("ISO:800", out var exact));
        Assert.AreEqual((SizeComparison.Equal, 800), (exact.Comparison, exact.Iso));

        Assert.IsTrue(PhotoFilter.TryParse("gps:NO", out var gps));
        Assert.AreEqual((PhotoTerm.Gps, false), (gps.Term, gps.Located));

        foreach (var malformed in new[] { "camera:", "camera:\" \"", "iso:fast", "iso:1234567890", "gps:", "taken:" })
            Assert.IsFalse(PhotoFilter.TryParse(malformed, out _), malformed);
        Assert.IsTrue(PhotoFilter.IsPhotoTerm("taken:"), "A malformed term is still a filter: ignored, not a word");
    }

    [TestMethod]
    public void QuotesKeepACamerasSpacesAndADashNegatesEveryPhotoTerm()
    {
        var group = SearchQuery.Parse("camera:\"apple iphone\" -taken:2024 -gps:yes taken:junk").Groups.Single();

        Assert.AreEqual("apple iphone", group.Photos.Single().Camera);
        Assert.HasCount(2, group.ExcludedFilters);
        Assert.AreEqual(PhotoTerm.Taken, group.ExcludedFilters[0].Photos.Single().Term);
        Assert.AreEqual(PhotoTerm.Gps, group.ExcludedFilters[1].Photos.Single().Term);
        Assert.IsEmpty(group.Include, "A malformed term is never a word");
    }
}
