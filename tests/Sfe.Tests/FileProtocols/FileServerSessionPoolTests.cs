using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.FileServers;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Tests.FileProtocols;

/// <summary>
/// <see cref="FileServerSessionPool"/>: sessions lent again for the same credentials only, several operations on one
/// session when the protocol allows it, at most the account's sessions open (an idle one of other credentials closed
/// to make room, else a wait, else busy), and sessions idle, closed or broken closed.
/// </summary>
[TestClass]
public sealed class FileServerSessionPoolTests
{
    private readonly FakeFileServer _server = new();
    private readonly List<FakeFileServerSession> _opened = [];
    private readonly SettableClock _clock = new();

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestMethod]
    public async Task ASessionGivenBackIsLentAgainForTheSameCredentialsOnly()
    {
        await using var pool = Pool(operationsPerSession: 1);

        var first = await LeaseAsync(pool, Account("a"));
        first.Dispose();
        var again = await LeaseAsync(pool, Account("a"));
        var other = await LeaseAsync(pool, Account("b"));

        Assert.AreSame(first.Session, again.Session);
        Assert.AreNotSame(again.Session, other.Session);
        Assert.HasCount(2, _opened);
        Assert.AreEqual(2, pool.OpenTo("ann@nas:22"));
    }

    [TestMethod]
    public async Task OneSessionServesSeveralOperationsAtOnceWhenTheProtocolCan()
    {
        await using var pool = Pool(operationsPerSession: 3);

        var leases = new[] { await LeaseAsync(pool, Account("a")), await LeaseAsync(pool, Account("a")) };

        Assert.AreSame(leases[0].Session, leases[1].Session);
        Assert.HasCount(1, _opened);
    }

    [TestMethod]
    public async Task AtMostTheAccountsSessionsAreOpenAndAWaitGetsOneFreed()
    {
        await using var pool = Pool(operationsPerSession: 1);
        var held = await LeaseAsync(pool, Account("a", most: 1));

        var waiting = LeaseAsync(pool, Account("a", most: 1));
        await Task.Delay(50, Token);
        Assert.IsFalse(waiting.IsCompleted);
        held.Dispose();
        var freed = await waiting;

        Assert.AreSame(held.Session, freed.Session);
        Assert.HasCount(1, _opened);
    }

    [TestMethod]
    public async Task AnIdleSessionOfOtherCredentialsIsClosedToMakeRoom()
    {
        await using var pool = Pool(operationsPerSession: 1);
        var other = await LeaseAsync(pool, Account("b", most: 1));
        other.Dispose();

        var lease = await LeaseAsync(pool, Account("a", most: 1));

        Assert.AreNotSame(other.Session, lease.Session);
        Assert.IsFalse(other.Session.IsOpen);
        Assert.AreEqual(1, pool.OpenTo("ann@nas:22"));
    }

    [TestMethod]
    public async Task AllSessionsBusyTooLongIsUnavailable()
    {
        await using var pool = Pool(operationsPerSession: 1, waitLimit: TimeSpan.FromMilliseconds(100));
        using var held = await LeaseAsync(pool, Account("a", most: 1));

        var busy = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            LeaseAsync(pool, Account("a", most: 1))
        );

        Assert.AreEqual(RemoteErrorKind.Unavailable, busy.Kind);
        Assert.StartsWith("All of the server's sessions are busy", busy.Message);
    }

    [TestMethod]
    public async Task SessionsIdleTooLongAreClosedAndOthersKept()
    {
        await using var pool = Pool(operationsPerSession: 1);
        var idle = await LeaseAsync(pool, Account("a"));
        idle.Dispose();
        using var busy = await LeaseAsync(pool, Account("b"));

        _clock.Now += FileServerSessionPool.IdleLimit;
        pool.CloseIdle();

        Assert.IsFalse(idle.Session.IsOpen);
        Assert.IsTrue(busy.Session.IsOpen);
        Assert.AreEqual(1, pool.OpenTo("ann@nas:22"));
    }

    [TestMethod]
    public async Task ASessionClosedOrBrokenIsNotLentAgain()
    {
        await using var pool = Pool(operationsPerSession: 1);
        var lost = await LeaseAsync(pool, Account("a"));
        ((FakeFileServerSession)lost.Session).Drop();
        lost.Dispose();
        var broken = await LeaseAsync(pool, Account("a"));
        broken.ReturnBroken();

        var fresh = await LeaseAsync(pool, Account("a"));

        Assert.HasCount(3, _opened);
        Assert.AreSame(_opened[2], fresh.Session);
        Assert.IsFalse(broken.Session.IsOpen);
    }

    [TestMethod]
    public async Task AFailedSignInFreesItsPlace()
    {
        await using var pool = Pool(operationsPerSession: 1);

        await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            pool.LeaseAsync(
                Account("a", most: 1),
                _ => throw new RemoteStorageException(RemoteErrorKind.CredentialsEnded, "No."),
                Token
            )
        );
        using var lease = await LeaseAsync(pool, Account("a", most: 1));

        Assert.AreEqual(1, pool.OpenTo("ann@nas:22"));
    }

    private FileServerSessionPool Pool(int operationsPerSession, TimeSpan? waitLimit = null) =>
        new(operationsPerSession, _clock, waitLimit);

    private static FileServerAccount Account(string key, int most = 4) => new("ann@nas:22", key, most);

    private Task<FileServerLease> LeaseAsync(FileServerSessionPool pool, FileServerAccount account) =>
        pool.LeaseAsync(
            account,
            _ =>
            {
                var session = new FakeFileServerSession(_server);
                lock (_opened)
                    _opened.Add(session);
                return Task.FromResult<IFileServerSession>(session);
            },
            Token
        );

    private sealed class SettableClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
