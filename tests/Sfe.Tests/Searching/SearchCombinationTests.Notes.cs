using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Search;

namespace Otools.Net.Sfe.Tests.Searching;

/// <summary>
/// The files' descriptions (<c>desc:</c>, agents/docs/features/descriptions.md): text within, quoted phrases,
/// <c>desc:yes</c> / <c>desc:no</c>, negatable, combined with other terms, malformed ones ignored.
/// </summary>
public sealed partial class SearchCombinationTests
{
    [TestMethod]
    [DataRow("desc:beach", Photo + "|" + Holiday)]
    [DataRow("desc:BEACH", Photo + "|" + Holiday)]
    [DataRow("desc:\"by the sea\"", Photo)]
    [DataRow("desc:yes", Photo + "|" + Holiday + "|" + RFile1)]
    [DataRow("desc:\"yes\"", RFile1)]
    [DataRow("desc:100%", "")]
    [DataRow("desc:beach -desc:sea", Holiday)]
    [DataRow("desc:beach e:mp4", Holiday)]
    [DataRow("desc:sea, desc:yes", Photo + "|" + Holiday + "|" + RFile1)]
    [DataRow("episode desc:no", Episode2 + "|" + Episode10)]
    public Task FindsByTheDescription(string query, string expected) => AssertFindsAsync(query, expected);

    [TestMethod]
    public async Task MalformedDescriptionTermsAreIgnored()
    {
        var all = await SearchPathsAsync("s:>=0b");

        foreach (var term in new[] { "desc:", "desc:\"\"", "-desc:" })
            CollectionAssert.AreEquivalent(all, await SearchPathsAsync(term), $"“{term}” ignored, not a word");
    }

    [TestMethod]
    public void ReadsADescriptionTerm()
    {
        Assert.IsTrue(NoteFilter.TryParse("DESC:Yes", out var described));
        Assert.AreEqual(new NoteFilter(true), described);
        Assert.IsTrue(NoteFilter.TryParse("desc:no", out var none));
        Assert.AreEqual(new NoteFilter(false), none);
        Assert.IsTrue(NoteFilter.TryParse("desc:\"no\"", out var word));
        Assert.AreEqual(new NoteFilter(true, "no"), word);
        Assert.IsFalse(NoteFilter.TryParse("description:x", out _));
    }

    /// <summary>
    /// Media/photo.jpg: "A day at the beach, by the sea." Media/Holiday 2020.mp4: "Beach volleyball". RFile1.txt:
    /// "Said yes". Every other file: none.
    /// </summary>
    private async Task DescribeLibraryAsync()
    {
        await using var db = await _services
            .Get<IDbContextFactory<SfeDbContext>>()
            .CreateDbContextAsync(TestContext.CancellationToken);
        foreach (
            var (path, text) in new[]
            {
                (Photo, "A day at the **beach**, by the sea."),
                (Holiday, "Beach volleyball"),
                (RFile1, "Said yes"),
            }
        )
        {
            var fullName = _library.FullPath(path);
            var id = await db
                .Files.Where(f => f.FullName == fullName)
                .Select(f => f.Id)
                .SingleAsync(TestContext.CancellationToken);
            db.FileNotes.Add(
                new FileNote
                {
                    FileId = id,
                    Text = text,
                    UpdatedAt = DateTime.UtcNow,
                }
            );
        }
        await db.SaveChangesAsync(TestContext.CancellationToken);
    }
}
