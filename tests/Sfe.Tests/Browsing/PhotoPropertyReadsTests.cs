using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Files.PropertyReads;
using Otools.Net.Sfe.Core.Indexing;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Browsing;

/// <summary>The photo details of the properties: from the file, else from the index (<see cref="PhotoPropertyReads"/>).
/// </summary>
[TestClass]
public sealed class PhotoPropertyReadsTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task AFileThatCantBeReadShowsWhatTheIndexKept()
    {
        using var library = new TestLibrary();
        await using var services = await CoreServices.CreateAsync(library);
        var token = TestContext.CancellationToken;
        await services.Get<DirectoryIndexer>().IndexAsync(library.Root, true, new ScanProgress(), token);
        var fullName = library.FullPath("Media/photo.jpg");
        await using (var db = await services.Get<IDbContextFactory<SfeDbContext>>().CreateDbContextAsync(token))
        {
            await db
                .Files.Where(f => f.FullName == fullName)
                .ExecuteUpdateAsync(
                    s =>
                        s.SetProperty(f => f.TakenAt, new DateTime(2024, 7, 14, 18, 30, 0))
                            .SetProperty(f => f.TakenAtOffset, (short)120)
                            .SetProperty(f => f.CameraModel, "X100V")
                            .SetProperty(f => f.Iso, 800)
                            .SetProperty(f => f.Latitude, 38.7)
                            .SetProperty(f => f.Longitude, -9.1),
                    token
                );
        }
        var reads = services.Get<PhotoPropertyReads>();

        Assert.IsTrue((await reads.ReadAsync(fullName, token)).FromFile, "Readable: the file, even with nothing in it");
        File.Delete(fullName);
        var kept = await reads.ReadAsync(fullName, token);

        Assert.IsFalse(kept.FromFile);
        Assert.AreEqual(new DateTime(2024, 7, 14, 18, 30, 0), kept.TakenAt);
        Assert.AreEqual(
            (120, "X100V", 800, 38.7, -9.1),
            (kept.TakenAtOffset, kept.CameraModel, kept.Iso, kept.Latitude, kept.Longitude)
        );
        Assert.IsNull(kept.Lens, "Not kept in the index");
        Assert.IsFalse((await reads.ReadAsync(library.FullPath("Media/none.jpg"), token)).FromFile);
        Assert.AreSame(PhotoProperties.None, await reads.ReadAsync(library.FullPath("RFile1.txt"), token));
    }
}
