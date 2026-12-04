using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Otools.Net.Sfe.Core.Access.PersonalPlaces;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Accounts;

/// <summary>
/// Recent files recorded at once on SQL Server (the suite's server runs on SQLite or PostgreSQL): inconclusive
/// without <c>SFE_TEST_SQLSERVER</c>.
/// </summary>
[TestClass]
[TestCategory("SqlServer")]
public sealed class RecentFileSqlServerTests
{
    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestMethod]
    public async Task FilesOpenedAtOnceByOneAccountAreAllRecorded()
    {
        await using var scratch = SqlServerScratch.Create();
        var (userId, tenantId) = await AccountAsync(scratch);
        var service = new RecentFileService(
            new PooledDbContextFactory<AccessDbContext>(scratch.AccessOptions()),
            TimeProvider.System
        );

        await RecentFileRaces.RecordAtOnceAsync(service, userId, tenantId, Token);
    }

    /// <summary>The accounts' tables, with one space and one account.</summary>
    private async Task<(int UserId, int TenantId)> AccountAsync(SqlServerScratch scratch)
    {
        await using var db = scratch.Access();
        await db.Database.MigrateAsync(Token);
        var tenant = new Tenant
        {
            Slug = "home",
            Name = "Home",
            Created = DateTime.UtcNow,
        };
        var user = new UserAccount
        {
            UserName = "admin",
            SecurityStamp = "stamp",
            Created = DateTime.UtcNow,
        };
        db.AddRange(tenant, user);
        await db.SaveChangesAsync(Token);
        return (user.Id, tenant.Id);
    }
}
