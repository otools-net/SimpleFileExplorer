using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;

namespace Otools.Net.Sfe.Tests.Searching;

/// <summary>
/// The details read from pictures and videos (<c>taken:</c>, <c>camera:</c>, <c>iso:</c>, <c>gps:</c>): negatable,
/// combined with other terms, malformed ones ignored.
/// </summary>
public sealed partial class SearchCombinationTests
{
    [TestMethod]
    [DataRow("taken:2024", Photo + "|" + Episode2)]
    [DataRow("TAKEN:2024-07", Photo + "|" + Episode2)]
    [DataRow("taken:2024-7-14", Photo)]
    [DataRow("taken:=2024-07-14", Photo)]
    [DataRow("taken:2024-07-01..2024-07-30", Photo)]
    [DataRow("taken:2024-07-01..2024-07-31", Photo + "|" + Episode2)]
    [DataRow("taken:2020..2024", Holiday + "|" + Photo + "|" + Episode2)]
    [DataRow("taken:<2024", Holiday)]
    [DataRow("taken:<=2020", Holiday)]
    [DataRow("taken:>2020", Photo + "|" + Episode2)]
    [DataRow("taken:>=2020-08-01", Holiday + "|" + Photo + "|" + Episode2)]
    [DataRow("taken:>2024-07-31", "")]
    [DataRow("taken:2021", "")]
    [DataRow("camera:fuji", Photo)]
    [DataRow("camera:\"X100V\"", Photo)]
    [DataRow("CAMERA:IPHONE", Holiday)]
    [DataRow("camera:\"apple iphone\"", Holiday)]
    [DataRow("camera:\"fujifilm x100\"", Photo)]
    [DataRow("camera:pixel", Episode2)]
    [DataRow("camera:100%", "")]
    [DataRow("iso:>3200", Photo)]
    [DataRow("iso:100", Holiday)]
    [DataRow("iso:=100", Holiday)]
    [DataRow("iso:<=6400", Photo + "|" + Holiday)]
    [DataRow("iso:<100", "")]
    [DataRow("gps:yes", Photo + "|" + Episode2)]
    [DataRow("taken:2024 gps:yes -camera:fuji", Episode2)]
    [DataRow("type:image taken:2024", Photo)]
    [DataRow("iso:>3200, camera:pixel", Photo + "|" + Episode2)]
    public Task FindsByThePhotoDetails(string query, string expected) => AssertFindsAsync(query, expected);

    [TestMethod]
    public async Task MalformedPhotoTermsAreIgnored()
    {
        var all = await SearchPathsAsync("s:>=0b");

        foreach (
            var term in new[]
            {
                "taken:July",
                "taken:2024-13",
                "taken:2024-02-30",
                "taken:2024-07..2024-06",
                "taken:..2024",
                "taken:9999",
                "iso:high",
                "iso:>",
                "gps:maybe",
                "camera:",
                "camera:\"\"",
                "-taken:",
            }
        )
        {
            CollectionAssert.AreEquivalent(all, await SearchPathsAsync(term), $"“{term}” ignored, not a word");
        }
        CollectionAssert.AreEquivalent(
            all.Except([Photo, Episode2]).ToArray(),
            await SearchPathsAsync("gps:no"),
            "Files without a location"
        );
    }

    /// <summary>
    /// photo.jpg: taken 14 July 2024 at 18:30 (+02:00), FUJIFILM X100V, ISO 6400, in Lisbon. Holiday 2020.mp4: taken
    /// 1 August 2020 at 10:00 (no offset), Apple iPhone 11, ISO 100, no location. Episode 2.mkv: taken 31 July 2024 at
    /// 23:59:59, a model alone (Pixel 6), no ISO, in London. Every other file: no details.
    /// </summary>
    private async Task SetPhotoDetailsAsync()
    {
        await using var db = await _services
            .Get<IDbContextFactory<SfeDbContext>>()
            .CreateDbContextAsync(TestContext.CancellationToken);
        foreach (
            var (path, taken, offset, make, model, iso, latitude, longitude) in new (
                string,
                DateTime,
                short?,
                string?,
                string,
                int?,
                double?,
                double?
            )[]
            {
                (Photo, new(2024, 7, 14, 18, 30, 0), 120, "FUJIFILM", "X100V", 6400, 38.7223, -9.1393),
                (Holiday, new(2020, 8, 1, 10, 0, 0), null, "Apple", "iPhone 11", 100, null, null),
                (Episode2, new(2024, 7, 31, 23, 59, 59), null, null, "Pixel 6", null, 51.5072, -0.1276),
            }
        )
        {
            var fullName = _library.FullPath(path);
            Assert.AreEqual(
                1,
                await db
                    .Files.Where(f => f.FullName == fullName)
                    .ExecuteUpdateAsync(
                        s =>
                            s.SetProperty(f => f.TakenAt, taken)
                                .SetProperty(f => f.TakenAtOffset, offset)
                                .SetProperty(f => f.CameraMake, make)
                                .SetProperty(f => f.CameraModel, model)
                                .SetProperty(f => f.Iso, iso)
                                .SetProperty(f => f.Latitude, latitude)
                                .SetProperty(f => f.Longitude, longitude),
                        TestContext.CancellationToken
                    )
            );
        }
    }
}
