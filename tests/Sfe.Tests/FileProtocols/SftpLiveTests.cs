using System.Text;
using System.Text.RegularExpressions;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.Sftp;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Tests.FileProtocols;

/// <summary>
/// <see cref="SftpProvider"/> with SSH.NET against a real SFTP server: inconclusive unless
/// <c>SFE_TEST_SFTP_ADDRESS</c> names one (<c>localhost:2231/files</c>), with <c>SFE_TEST_SFTP_NAME</c> /
/// <c>_PASSWORD</c> (<c>ann</c> / <c>pass word 1</c>) and, for the key sign-in, <c>SFE_TEST_SFTP_KEY</c> (a private key
/// file) and <c>_PASSPHRASE</c>. <c>agents/tools/sftp-check/run.sh</c> starts two in Docker (OpenSSH, rclone) and runs
/// these against each: never in CI. The sign-in goes the person's way: the server's key read from the first refusal,
/// then typed back. With <c>SFE_TEST_SFTP_CONTAINER</c>, the server's container is restarted under a session kept
/// open (<see cref="LiveFileServers"/>). Each test works in a folder of its own, removed after; files of a few kB to
/// 3 MB, no load.
/// </summary>
[TestClass]
[TestCategory("LiveSftp")]
[DoNotParallelize]
public sealed partial class SftpLiveTests
{
    private static readonly string? Address = Environment.GetEnvironmentVariable("SFE_TEST_SFTP_ADDRESS");
    private static readonly string Name = Environment.GetEnvironmentVariable("SFE_TEST_SFTP_NAME") ?? "ann";
    private static readonly string Password = Environment.GetEnvironmentVariable("SFE_TEST_SFTP_PASSWORD")
        ?? "pass word 1";

    /// <summary>The servers are on this computer.</summary>
    private static readonly ConnectionOptions Options = new() { AllowPrivateAddresses = true };

    private readonly SftpProvider _provider = new(new SftpConnector());
    private string _hostKey = null!;
    private string _credentials = null!;
    private string _folder = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        if (string.IsNullOrEmpty(Address))
            Assert.Inconclusive("Set SFE_TEST_SFTP_ADDRESS (agents/tools/sftp-check/run.sh) to run these.");
        var first = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            _provider.BeginSignInAsync(Start(("password", Password)), Token)
        );
        _hostKey = Fingerprint().Match(first.Message).Value;
        var step = await _provider.BeginSignInAsync(Start(("password", Password), ("hostKey", _hostKey)), Token);
        _credentials = step.Grant!.Credentials;
        _folder = $"sfe-live-{Guid.NewGuid():N}";
        await using var top = _provider.Open(_credentials, "", Options);
        await top.CreateFolderAsync(_folder, Token);
    }

    [TestCleanup]
    public async Task CleanupAsync()
    {
        if (string.IsNullOrEmpty(Address) || _credentials is null)
            return;
        await using (var top = _provider.Open(_credentials, "", Options))
            await top.DeleteAsync(_folder, CancellationToken.None);
        await _provider.DisposeAsync();
    }

    [TestMethod]
    public async Task ReadsAtOnceShareOneSessionAndEachGetsItsBytes()
    {
        var bytes = new byte[256 * 1024];
        new Random(8).NextBytes(bytes);
        await using (var storage = Open())
            await UploadAsync(storage, "shared.bin", bytes);

        var reads = Enumerable
            .Range(0, 8)
            .Select(async part =>
            {
                await using var storage = Open();
                var from = part * 32 * 1024;
                await using var content = await storage.OpenReadAsync(
                    "shared.bin",
                    new RemoteRange(from, from + 32 * 1024 - 1),
                    Token
                );
                return (from, await BytesAsync(content));
            });

        foreach (var (from, read) in await Task.WhenAll(reads))
            CollectionAssert.AreEqual(bytes[from..(from + 32 * 1024)], read);
    }

    [TestMethod]
    public async Task ASessionLostWhenTheServerRestartsIsOpenedAgain()
    {
        var container = Environment.GetEnvironmentVariable("SFE_TEST_SFTP_CONTAINER");
        if (string.IsNullOrEmpty(container))
            Assert.Inconclusive("Set SFE_TEST_SFTP_CONTAINER to the server's Docker container to run this.");
        await using var storage = Open();
        await UploadAsync(storage, "kept.txt", "kept");

        var address = SftpAddress.Parse(Address)!;
        await LiveFileServers.RestartAsync(container, address.Host, address.Port, "SSH-", Token);
        var item = await storage.GetAsync("kept.txt", Token);
        var listed = await storage.ListAsync("", null, Token);

        Assert.AreEqual((long?)4, item!.Size);
        Assert.HasCount(1, listed.Items);
    }

    [TestMethod]
    public async Task TheServersKeyIsShownThenKeptAndAWrongPasswordRefused()
    {
        var refused = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            _provider.BeginSignInAsync(Start(("password", "wrong"), ("hostKey", _hostKey)), Token)
        );
        var otherKey = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            _provider.BeginSignInAsync(Start(("password", Password), ("hostKey", "SHA256:abc")), Token)
        );

        StringAssert.StartsWith(_hostKey, "SHA256:");
        Assert.AreEqual(SftpSignIn.RefusedProblem, refused.Message);
        Assert.Contains(_hostKey, otherKey.Message);
        Assert.AreEqual(_hostKey, SftpCredentials.Read(_credentials).HostKey);
        TestContext.WriteLine($"Server's key: {_hostKey}; folder: {SftpCredentials.Read(_credentials).Folder}");
    }

    [TestMethod]
    public async Task APrivateKeySignsIn()
    {
        var file = Environment.GetEnvironmentVariable("SFE_TEST_SFTP_KEY");
        if (string.IsNullOrEmpty(file))
            Assert.Inconclusive("Set SFE_TEST_SFTP_KEY to a private key's file to run this.");
        var pasted = (await File.ReadAllTextAsync(file, Token)).ReplaceLineEndings(" ");
        var passphrase = Environment.GetEnvironmentVariable("SFE_TEST_SFTP_PASSPHRASE") ?? "";
        var start = Start(("key", pasted), ("passphrase", passphrase), ("hostKey", _hostKey)) with
        {
            Kind = SignInKind.Key,
        };

        var step = await _provider.BeginSignInAsync(start, Token);
        await using var storage = _provider.Open(step.Grant!.Credentials, _folder, Options);

        Assert.IsEmpty((await storage.ListAsync("", null, Token)).Items);
    }

    [TestMethod]
    public async Task NamesOfEveryKindAreMadeListedAndFound()
    {
        await using var storage = Open();
        string[] names = ["A b#c", "50% été?", "emoji 🎞", "x+y=z&w"];

        foreach (var name in names)
            await storage.CreateFolderAsync(name, Token);
        await UploadAsync(storage, "A b#c/50% file.txt", "hello");
        var listed = (await storage.ListAsync("", null, Token)).Items.Select(i => i.Name).Order().ToArray();
        var inside = (await storage.ListAsync("A b#c", null, Token)).Items.Single();

        CollectionAssert.AreEqual(names.Order().ToArray(), listed);
        Assert.AreEqual(("A b#c/50% file.txt", (long?)5, false), (inside.Path, inside.Size, inside.IsFolder));
        Assert.IsNotNull(inside.Modified);
        Assert.IsTrue((await storage.GetAsync("emoji 🎞", Token))!.IsFolder);
        Assert.IsNull(await storage.GetAsync("none", Token));
        var taken = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.CreateFolderAsync("A b#c", Token)
        );
        Assert.AreEqual(RemoteErrorKind.Exists, taken.Kind);
    }

    [TestMethod]
    public async Task AFileUploadedInPartsIsReadWholeAndInPartWithItsDate()
    {
        await using var storage = Open();
        var bytes = new byte[3 * 1024 * 1024];
        new Random(6).NextBytes(bytes);
        var modified = new DateTimeOffset(2024, 5, 6, 7, 8, 9, TimeSpan.Zero);

        var upload = await storage.BeginUploadAsync("Deep/er/big.bin", bytes.Length, Token);
        await storage.AppendUploadAsync(upload, 0, new MemoryStream(bytes, 0, 1_000_000), Token);
        var wrong = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.AppendUploadAsync(upload, 0, new MemoryStream(bytes, 0, 10), Token)
        );
        var rest = new MemoryStream(bytes, 1_000_000, bytes.Length - 1_000_000);
        await storage.AppendUploadAsync(upload, 1_000_000, rest, Token);
        var target = new RemoteUploadTarget("Deep/er/big.bin", bytes.Length, RemoteConflict.Fail, modified);
        var item = await storage.FinishUploadAsync(upload, target, Token);
        await using var whole = await storage.OpenReadAsync("Deep/er/big.bin", null, Token);
        await using var part = await storage.OpenReadAsync("Deep/er/big.bin", new RemoteRange(10, 19), Token);

        Assert.AreEqual((RemoteErrorKind.WrongOffset, (long?)1_000_000), (wrong.Kind, wrong.Offset));
        Assert.AreEqual((long?)bytes.Length, item.Size);
        Assert.AreEqual(modified.UtcDateTime, item.Modified);
        CollectionAssert.AreEqual(bytes, await BytesAsync(whole));
        CollectionAssert.AreEqual(bytes[10..20], await BytesAsync(part));
        Assert.HasCount(1, (await storage.ListAsync("Deep/er", null, Token)).Items);
    }

    [TestMethod]
    public async Task MovesAndClashesBehaveAsTheContractSays()
    {
        await using var storage = Open();
        await storage.CreateFolderAsync("Trips", Token);
        await UploadAsync(storage, "Trips/c.txt", "sea");
        await UploadAsync(storage, "a.txt", "aaa");
        await UploadAsync(storage, "b.txt", "bee");

        var moved = await storage.MoveAsync("Trips", "Journeys", RemoteConflict.Fail, Token);
        var failed = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.MoveAsync("b.txt", "a.txt", RemoteConflict.Fail, Token)
        );
        await storage.MoveAsync("b.txt", "a.txt", RemoteConflict.Replace, Token);
        var both = await UploadAsync(storage, "a.txt", "two", RemoteConflict.KeepBoth);
        var into = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            storage.MoveAsync("Journeys", "Journeys/In", RemoteConflict.Fail, Token)
        );

        Assert.AreEqual(("Journeys", true), (moved.Path, moved.IsFolder));
        Assert.AreEqual("sea", await TextAsync(storage, "Journeys/c.txt"));
        Assert.AreEqual(RemoteErrorKind.Exists, failed.Kind);
        Assert.AreEqual("bee", await TextAsync(storage, "a.txt"));
        Assert.AreEqual(("a (2).txt", "two"), (both.Path, await TextAsync(storage, "a (2).txt")));
        Assert.IsNull(await storage.GetAsync("b.txt", Token));
        Assert.AreEqual(RemoteErrorKind.Refused, into.Kind);
    }

    [TestMethod]
    public async Task DeletesAreForGoodAndTheSpaceIsAskedSafely()
    {
        await using var storage = Open();
        await storage.CreateFolderAsync("Gone", Token);
        await storage.CreateFolderAsync("Gone/Deeper", Token);
        await UploadAsync(storage, "Gone/Deeper/x.txt", "x");

        await storage.DeleteAsync("Gone", Token);
        var missing = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() => storage.DeleteAsync("Gone", Token));
        var space = await storage.SpaceAsync(Token);

        Assert.IsNull(await storage.GetAsync("Gone", Token));
        Assert.AreEqual(RemoteErrorKind.NotFound, missing.Kind);
        Assert.IsTrue(space is null || space.Used >= 0 && space.Total >= space.Used);
        TestContext.WriteLine($"Space told: {space}");
    }

    private IRemoteStorage Open() => _provider.Open(_credentials, _folder, Options);

    private static SignInStart Start(params (string Id, string Value)[] fields)
    {
        var all = new Dictionary<string, string> { ["address"] = Address!, ["name"] = Name };
        foreach (var (id, value) in fields)
            all[id] = value;
        return new SignInStart(SignInKind.Password, Options, null, "state", all);
    }

    private Task<RemoteItem> UploadAsync(
        IRemoteStorage storage,
        string path,
        string text,
        RemoteConflict conflict = RemoteConflict.Fail
    ) => UploadAsync(storage, path, Encoding.UTF8.GetBytes(text), conflict);

    private async Task<RemoteItem> UploadAsync(
        IRemoteStorage storage,
        string path,
        byte[] bytes,
        RemoteConflict conflict = RemoteConflict.Fail
    )
    {
        var upload = await storage.BeginUploadAsync(path, bytes.Length, Token);
        await storage.AppendUploadAsync(upload, 0, new MemoryStream(bytes), Token);
        return await storage.FinishUploadAsync(upload, new RemoteUploadTarget(path, bytes.Length, conflict), Token);
    }

    private async Task<string> TextAsync(IRemoteStorage storage, string path)
    {
        await using var content = await storage.OpenReadAsync(path, null, Token);
        return Encoding.UTF8.GetString(await BytesAsync(content));
    }

    private async Task<byte[]> BytesAsync(RemoteContent content)
    {
        using var bytes = new MemoryStream();
        await content.Stream.CopyToAsync(bytes, Token);
        return bytes.ToArray();
    }

    [GeneratedRegex(@"SHA256:[A-Za-z0-9+/]+")]
    private static partial Regex Fingerprint();
}
