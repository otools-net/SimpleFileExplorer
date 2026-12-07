using Otools.Net.Sfe.Core.Access.Quotas;

namespace Otools.Net.Sfe.Tests.Accounts.Quotas;

/// <summary>
/// The ledger read again from the accounts' database while a count comes in (agents/docs/features/quotas.md): a read
/// made before the count was stored must not take the count back, else what was written since looked like room.
/// </summary>
[TestClass]
public sealed class QuotaLedgerTests
{
    private const string Home = "Homes/alice";
    private static readonly DateTimeOffset Start = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void ACountStoredWhileTheAccountsWereReadIsKept()
    {
        var ledger = Loaded(countedBytes: 0);
        var count = CountAfterWriting(ledger, 600);
        var readFrom = ledger.CountsDone;

        ledger.Counted(count, 600, Start.UtcDateTime.AddMinutes(1));
        ledger.Load([Account(countedBytes: 0)], 2, readFrom, Start.AddMinutes(1));

        Assert.AreEqual(600, ledger.LimitsAt(Home).Single().UsedBytes, "The database didn't have the count yet");
    }

    [TestMethod]
    public void AReadAfterTheCountTakesTheDatabases()
    {
        var ledger = Loaded(countedBytes: 0);
        var count = CountAfterWriting(ledger, 600);
        ledger.Counted(count, 600, Start.UtcDateTime.AddMinutes(1));

        ledger.Load([Account(countedBytes: 700)], 2, ledger.CountsDone, Start.AddMinutes(2));

        Assert.AreEqual(700, ledger.LimitsAt(Home).Single().UsedBytes);
    }

    [TestMethod]
    public void WritesSinceTheCountStayAcrossAReload()
    {
        var ledger = Loaded(countedBytes: 100);
        ledger.Wrote($"{Home}/a.bin", 50);

        ledger.Load([Account(countedBytes: 100)], 2, ledger.CountsDone, Start.AddMinutes(1));

        Assert.AreEqual(150, ledger.LimitsAt(Home).Single().UsedBytes);
    }

    private static QuotaLedger Loaded(long countedBytes)
    {
        var ledger = new QuotaLedger();
        ledger.Load([Account(countedBytes)], 1, ledger.CountsDone, Start);
        return ledger;
    }

    /// <summary><paramref name="bytes"/> written into the home folder, and its count due once quiet.</summary>
    private static QuotaCount CountAfterWriting(QuotaLedger ledger, long bytes)
    {
        ledger.Wrote($"{Home}/kept.bin", bytes);
        ledger.Changed(Home, Start);
        var count = ledger.Due(Start.AddMinutes(1), QuotaTimings.Default).Single();
        Assert.AreEqual(bytes, count.Added);
        return count;
    }

    /// <summary>Alice as the database has her: a 1 MB limit, her home at <paramref name="countedBytes"/>.</summary>
    private static QuotaAccount Account(long countedBytes) =>
        new()
        {
            UserId = 2,
            UserName = "alice",
            Home = Home,
            OwnLimitMegabytes = 1,
            LimitBytes = 1024 * 1024,
            CountedBytes = countedBytes,
            CountedPath = Home,
            CountedAt = Start.UtcDateTime,
        };
}
