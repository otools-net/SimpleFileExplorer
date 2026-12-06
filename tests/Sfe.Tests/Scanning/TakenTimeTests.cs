using Otools.Net.Sfe.Core.Indexing.PhotoMetadata;

namespace Otools.Net.Sfe.Tests.Scanning;

/// <summary>
/// The date and place forms of EXIF, XMP, IPTC and QuickTime, as <see cref="PhotoDetailsReader"/> reads them.
/// </summary>
[TestClass]
public sealed class TakenTimeTests
{
    [TestMethod]
    [DataRow("2024:07:14 10:30:15", "+02:00", "2024-07-14 10:30:15", 120)]
    [DataRow("2024:07:14 10:30:15", "-05:30", "2024-07-14 10:30:15", -330)]
    [DataRow("2024:07:14 10:30:15\0", null, "2024-07-14 10:30:15", null)]
    [DataRow("2024:07:14 10:30", "   :  ", "2024-07-14 10:30:00", null)]
    [DataRow("2024-07-14 10:30:15", "+15:00", "2024-07-14 10:30:15", null)]
    public void ReadsExifDates(string value, string? offset, string local, int? minutes)
    {
        var taken = TakenTime.FromExif(value, offset)!.Value;

        Assert.AreEqual(DateTime.Parse(local, System.Globalization.CultureInfo.InvariantCulture), taken.Local);
        Assert.AreEqual(minutes is { } m ? TimeSpan.FromMinutes(m) : null, taken.Offset);
    }

    [TestMethod]
    [DataRow("0000:00:00 00:00:00")]
    [DataRow("    :  :     :  :  ")]
    [DataRow("1601:01:01 00:00:00")]
    [DataRow("")]
    [DataRow(null)]
    public void LeavesOutBlankAndPlaceholderDates(string? value) => Assert.IsNull(TakenTime.FromExif(value, null));

    [TestMethod]
    [DataRow("2024-07-14T10:30:15+02:00", "2024-07-14 10:30:15", 120)]
    [DataRow("2024-07-14T10:30:15-0500", "2024-07-14 10:30:15", -300)]
    [DataRow("2024-07-14T10:30:15Z", "2024-07-14 10:30:15", 0)]
    [DataRow("2024-07-14T10:30:15.25", "2024-07-14 10:30:15", null)]
    [DataRow("2024-07-14T10:30", "2024-07-14 10:30:00", null)]
    [DataRow("2024-07-14", "2024-07-14 00:00:00", null)]
    public void ReadsIsoDates(string value, string local, int? minutes)
    {
        var taken = TakenTime.FromIso(value)!.Value;

        Assert.AreEqual(DateTime.Parse(local, System.Globalization.CultureInfo.InvariantCulture), taken.Local);
        Assert.AreEqual(minutes is { } m ? TimeSpan.FromMinutes(m) : null, taken.Offset);
    }

    [TestMethod]
    [DataRow("2024")]
    [DataRow("2024-07")]
    [DataRow("yesterday")]
    public void LeavesOutIsoDatesVaguerThanADay(string value) => Assert.IsNull(TakenTime.FromIso(value));

    [TestMethod]
    public void ReadsIptcDatesAndTimes()
    {
        Assert.AreEqual(
            new TakenTime(new DateTime(2023, 1, 2, 15, 30, 0), TimeSpan.FromHours(1)),
            TakenTime.FromIptc("20230102", "153000+0100")
        );
        Assert.AreEqual(new TakenTime(new DateTime(2023, 1, 2), null), TakenTime.FromIptc("2023:01:02", null));
        Assert.IsNull(TakenTime.FromIptc("2023", "153000"));
    }

    [TestMethod]
    public void ShowsAUtcMomentOnTheZonesClockAndLeavesOutZeroDates()
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("Test-03", TimeSpan.FromHours(-3), "Test-03", "Test-03");
        var utc = new DateTime(2024, 7, 14, 8, 30, 15, DateTimeKind.Utc);

        Assert.AreEqual(
            new TakenTime(new DateTime(2024, 7, 14, 5, 30, 15), TimeSpan.FromHours(-3)),
            TakenTime.FromUtc(utc, zone)
        );
        Assert.IsNull(TakenTime.FromUtc(new DateTime(1904, 1, 1), zone));
        Assert.IsNull(TakenTime.FromUtc(DateTime.UnixEpoch, zone));
    }

    [TestMethod]
    [DataRow("+38.7140-009.1393+012.000/", 38.714, -9.1393)]
    [DataRow("-33.8568+151.2153/", -33.8568, 151.2153)]
    [DataRow("+3842.84-00908.36/", 38.714, -9.139333)]
    [DataRow("+384250.4-0090821.6/", 38.714, -9.1393)]
    public void ReadsIso6709Points(string value, double latitude, double longitude)
    {
        var point = Coordinates.FromIso6709(value)!.Value;

        Assert.AreEqual(latitude, point.Latitude, 1e-4);
        Assert.AreEqual(longitude, point.Longitude, 1e-4);
    }

    [TestMethod]
    [DataRow("38,42.84N", 38.714)]
    [DataRow("9,8,21.6W", -9.1393)]
    [DataRow("33,51.408S", -33.8568)]
    public void ReadsXmpCoordinates(string value, double degrees) =>
        Assert.AreEqual(degrees, Coordinates.FromXmp(value)!.Value, 1e-4);

    [TestMethod]
    public void LeavesOutPositionsCamerasWriteWithoutAFix()
    {
        Assert.IsFalse(Coordinates.IsPlausible(0, 0));
        Assert.IsFalse(Coordinates.IsPlausible(91, 10));
        Assert.IsTrue(Coordinates.IsPlausible(0, 10));
        Assert.IsNull(Coordinates.FromIso6709("+0-0/"));
    }
}
