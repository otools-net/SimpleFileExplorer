using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Settings.Levels;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.AppSettings;

/// <summary>
/// The settings of the libraries when their database can't be read (<see cref="SettingRows"/>): the server's apply,
/// quietly before the database was ever read (a first start), with one warning per outage after.
/// </summary>
[TestClass]
public sealed class SettingRowsOutageTests
{
    private readonly WarningLog _log = new();
    private readonly string _folder = Path.Combine(
        Path.GetTempPath(),
        "sfe-setting-rows-" + Guid.NewGuid().ToString("N")
    );
    private SwitchableFactory _factory = null!;
    private AccessChanges _changes = null!;
    private ILoggerFactory _loggers = null!;

    [TestInitialize]
    public void Initialize()
    {
        Directory.CreateDirectory(_folder);
        _factory = new SwitchableFactory(Path.Combine(_folder, "access.db"));
        _changes = new AccessChanges();
        _loggers = LoggerFactory.Create(_log.AddTo);
    }

    [TestCleanup]
    public void Cleanup()
    {
        _loggers.Dispose();
        _log.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public void ADatabaseNotMadeYetIsNoWarning()
    {
        var rows = Rows();

        Assert.IsNull(rows.DefaultTenantId());
        Assert.IsEmpty(rows.ForTenant(1));
        Assert.IsEmpty(_log.Entries, _log.ToString());
    }

    [TestMethod]
    public void ADatabaseThatStopsAnsweringIsOneWarningUntilItAnswersAgain()
    {
        _factory.Create();
        var rows = Rows();
        Assert.IsNull(rows.DefaultTenantId());

        _factory.Broken = true;
        _changes.Changed();
        Assert.IsNull(rows.DefaultTenantId());
        Assert.IsEmpty(rows.ForTenant(1));
        Assert.HasCount(1, _log.Entries, _log.ToString());
        StringAssert.Contains(_log.Entries.Single(), "Cannot read the settings of the libraries");

        _factory.Broken = false;
        Assert.IsEmpty(rows.ForTenant(1));
        _factory.Broken = true;
        _changes.Changed();
        Assert.IsEmpty(rows.ForTenant(1));
        Assert.HasCount(2, _log.Entries, _log.ToString());
    }

    private SettingRows Rows() => new(_factory, _changes, _loggers.CreateLogger<SettingRows>());

    /// <summary>A SQLite accounts' database that can be made unreachable (its file's folder named wrong).</summary>
    private sealed class SwitchableFactory(string file) : IDbContextFactory<AccessDbContext>
    {
        public bool Broken { get; set; }

        public void Create()
        {
            using var db = CreateDbContext();
            db.Database.EnsureCreated();
        }

        public AccessDbContext CreateDbContext()
        {
            var path = Broken ? Path.Combine(file + ".missing", "access.db") : file;
            var options = new DbContextOptionsBuilder<AccessDbContext>()
                .UseSqlite($"Data Source={path};Mode={(Broken ? "ReadWrite" : "ReadWriteCreate")}")
                .Options;
            return new AccessDbContext(options);
        }
    }
}
