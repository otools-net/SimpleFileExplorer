using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Security.ServedFiles;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Browsing;

/// <summary>
/// What <see cref="ServerFiles"/> counts as the server's own files, from the configuration: its folders, its files, and
/// the SQLite database with its side files and the other spaces' indexes.
/// </summary>
[TestClass]
public sealed class ServerFilesTests
{
    [TestMethod]
    public void TheConfiguredFilesAndFoldersAreTheServers()
    {
        using var library = new TestLibrary();
        using var factory = ApiClients.CreateFactory(library);
        var files = factory.Services.GetRequiredService<ServerFiles>();
        var environment = factory.Services.GetRequiredService<IWebHostEnvironment>();

        string[] servers =
        [
            Path.Combine(environment.ContentRootPath, "appsettings.json"),
            Path.Combine(library.BasePath, "keys", "key.xml"),
            Path.Combine(library.LogsPath, "sfe.log"),
            Path.Combine(library.BasePath, "setup-code.txt"),
            Path.Combine(library.BasePath, "recovery-code.txt"),
            Path.Combine(library.BasePath, "installation.json"),
            library.SettingsPath,
        ];
        foreach (var path in servers)
            Assert.IsTrue(files.Contains(path), path);
        Assert.IsFalse(files.Contains(library.FullPath("Media/a.txt")));
        Assert.IsFalse(files.Contains(Path.Combine(library.BasePath, "other.txt")));
    }

    [TestMethod]
    public void TheSqliteDatabaseItsSideFilesAndTheOtherIndexesAreTheServers()
    {
        TestLibrary.RequireSqlite();
        using var library = new TestLibrary();
        using var factory = ApiClients.CreateFactory(library);
        var files = factory.Services.GetRequiredService<ServerFiles>();
        var folder = Path.GetDirectoryName(library.DatabasePath)!;

        foreach (var suffix in new[] { "", "-wal", "-shm", "-journal" })
            Assert.IsTrue(files.Contains(library.DatabasePath + suffix), suffix);
        Assert.IsTrue(files.Contains(Path.Combine(folder, "tenants", "media.db")));
        Assert.IsFalse(files.Contains(library.DatabasePath + "-other"));
    }
}
