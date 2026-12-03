using System.Text;
using System.Text.RegularExpressions;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.Ftp;
using Otools.Net.Sfe.Core.Connections.SignIns;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

namespace Otools.Net.Sfe.Tests.FileProtocols;

/// <summary>
/// <see cref="FtpProvider"/> with FluentFTP against a real FTP server: inconclusive unless <c>SFE_TEST_FTP_ADDRESS</c>
/// names one (<c>localhost:2121</c>, <c>ftps://localhost:2990</c>), with <c>SFE_TEST_FTP_NAME</c> / <c>_PASSWORD</c>
/// (<c>ann</c> / <c>pass word 1</c>) and <c>SFE_TEST_FTP_PLAIN=1</c> for plain FTP.
/// <c>agents/tools/ftp-check/run.sh</c> starts two in Docker (SFTPGo, vsftpd) and runs these against each: never in
/// CI. The sign-in goes the person's way: a certificate this computer doesn't trust read from the first refusal, then
/// typed back. With <c>SFE_TEST_FTP_CONTAINER</c>, the server's container is restarted under a session kept open
/// (<see cref="LiveFileServers"/>). Each test works in a folder of its own, removed after; files of a few kB to 3 MB.
/// </summary>
[TestClass]
[TestCategory("LiveFtp")]
[DoNotParallelize]
public sealed partial class FtpLiveTests
{
    private static readonly string? Address = Environment.GetEnvironmentVariable("SFE_TEST_FTP_ADDRESS");
    private static readonly string Name = Environment.GetEnvironmentVariable("SFE_TEST_FTP_NAME") ?? "ann";
    private static readonly string Password = Environment.GetEnvironmentVariable("SFE_TEST_FTP_PASSWORD")
        ?? "pass word 1";
    private static readonly bool Plain = Environment.GetEnvironmentVariable("SFE_TEST_FTP_PLAIN") == "1";

    /// <summary>The servers are on this computer.</summary>
    private static readonly ConnectionOptions Options = new() { AllowPrivateAddresses = true };

    private readonly FtpProvider _provider = new(new FtpConnector());
    private string? _certificate;
    private string _credentials = null!;
    private string _folder = null!;

    public TestContext TestContext { get; set; } = null!;

    private CancellationToken Token => TestContext.CancellationToken;

    [TestInitialize]
    public async Task InitializeAsync()
    {
        if (string.IsNullOrEmpty(Address))
            Assert.Inconclusive("Set SFE_TEST_FTP_ADDRESS (agents/tools/ftp-check/run.sh) to run these.");
        SignInStep step;
        try
        {
            step = await _provider.BeginSignInAsync(Start(("password", Password)), Token);
        }
        catch (RemoteStorageException first) when (Fingerprint().Match(first.Message) is { Success: true } seen)
        {
            _certificate = seen.Value;
            step = await _provider.BeginSignInAsync(Start(("password", Password), ("certificate", seen.Value)), Token);
        }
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
    public async Task ReadsAtOnceGetTheirBytesOverSessionsReusedAfterAPart()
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
        var all = await Task.WhenAll(reads);
        await using var after = Open();
        var listed = await after.ListAsync("", null, Token);

        foreach (var (from, read) in all)
            CollectionAssert.AreEqual(bytes[from..(from + 32 * 1024)], read);
        Assert.HasCount(1, listed.Items);
    }

    [TestMethod]
    public async Task ASessionLostWhenTheServerRestartsIsOpenedAgain()
    {
        var container = Environment.GetEnvironmentVariable("SFE_TEST_FTP_CONTAINER");
        if (string.IsNullOrEmpty(container))
            Assert.Inconclusive("Set SFE_TEST_FTP_CONTAINER to the server's Docker container to run this.");
        await using var storage = Open();
        await UploadAsync(storage, "kept.txt", "kept");

        var address = FtpAddress.Parse(Address)!;
        await LiveFileServers.RestartAsync(container, address.Host, address.Port, "220", Token);
        var item = await storage.GetAsync("kept.txt", Token);
        var listed = await storage.ListAsync("", null, Token);

        Assert.AreEqual((long?)4, item!.Size);
        Assert.HasCount(1, listed.Items);
    }

    [TestMethod]
    public async Task TheCertificateIsShownThenKeptAndAWrongPasswordRefused()
    {
        var refused = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            _provider.BeginSignInAsync(Start(("password", "wrong"), ("certificate", _certificate ?? "")), Token)
        );

        Assert.AreEqual(FtpSignIn.RefusedProblem, refused.Message);
        var kept = FtpCredentials.Read(_credentials);
        TestContext.WriteLine($"Security: {kept.Security}; certificate: {kept.Certificate}; folder: {kept.Folder}");
        if (Plain)
        {
            Assert.AreEqual((FtpSecurity.Plain, (string?)null), (kept.Security, kept.Certificate));
            return;
        }
        Assert.IsNotNull(_certificate, "run.sh's servers have a certificate this computer doesn't trust");
        Assert.AreEqual(FtpCertificates.Normalize(_certificate), kept.Certificate);
        var other = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() =>
            _provider.BeginSignInAsync(Start(("password", Password), ("certificate", "SHA256:AB")), Token)
        );
        Assert.Contains(_certificate, other.Message);
    }

    [TestMethod]
    public async Task NamesOfEveryKindAreMadeListedAndFound()
    {
        await using var storage = Open();
        string[] names = ["A b#c", "50% été", "emoji 🎞", "x+y=z&w"];

        foreach (var name in names)
            await storage.CreateFolderAsync(name, Token);
        await UploadAsync(storage, "A b#c/50% file.txt", "hello");
        var listed = (await storage.ListAsync("", null, Token)).Items.Select(i => i.Name).Order().ToArray();
        var inside = (await storage.ListAsync("A b#c", null, Token)).Items.Single();

        CollectionAssert.AreEqual(names.Order().ToArray(), listed);
        Assert.AreEqual(("A b#c/50% file.txt", (long?)5, false), (inside.Path, inside.Size, inside.IsFolder));
        Assert.IsNotNull(inside.Modified);
        Assert.IsTrue((await storage.GetAsync("emoji 🎞", Token))!.IsFolder);
        Assert.AreEqual((long?)5, (await storage.GetAsync("A b#c/50% file.txt", Token))!.Size);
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
        var whole = await BytesAsync(await storage.OpenReadAsync("Deep/er/big.bin", null, Token));
        var part = await BytesAsync(await storage.OpenReadAsync("Deep/er/big.bin", new RemoteRange(10, 19), Token));

        Assert.AreEqual((RemoteErrorKind.WrongOffset, (long?)1_000_000), (wrong.Kind, wrong.Offset));
        Assert.AreEqual((long?)bytes.Length, item.Size);
        Assert.AreEqual(modified.UtcDateTime, item.Modified);
        CollectionAssert.AreEqual(bytes, whole);
        CollectionAssert.AreEqual(bytes[10..20], part);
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

        Assert.AreEqual(("Journeys", true), (moved.Path, moved.IsFolder));
        Assert.AreEqual("sea", await TextAsync(storage, "Journeys/c.txt"));
        Assert.AreEqual(RemoteErrorKind.Exists, failed.Kind);
        Assert.AreEqual("bee", await TextAsync(storage, "a.txt"));
        Assert.AreEqual(("a (2).txt", "two"), (both.Path, await TextAsync(storage, "a (2).txt")));
        Assert.IsNull(await storage.GetAsync("b.txt", Token));
    }

    [TestMethod]
    public async Task DeletesAreForGoodAndNoSpaceIsTold()
    {
        await using var storage = Open();
        await storage.CreateFolderAsync("Gone", Token);
        await storage.CreateFolderAsync("Gone/Deeper", Token);
        await UploadAsync(storage, "Gone/Deeper/x.txt", "x");

        await storage.DeleteAsync("Gone", Token);
        var missing = await Assert.ThrowsExactlyAsync<RemoteStorageException>(() => storage.DeleteAsync("Gone", Token));

        Assert.IsNull(await storage.GetAsync("Gone", Token));
        Assert.AreEqual(RemoteErrorKind.NotFound, missing.Kind);
        Assert.IsNull(await storage.SpaceAsync(Token));
    }

    private IRemoteStorage Open() => _provider.Open(_credentials, _folder, Options);

    private static SignInStart Start(params (string Id, string Value)[] fields)
    {
        var all = new Dictionary<string, string>
        {
            ["address"] = Address!,
            ["name"] = Name,
            ["plain"] = Plain ? "true" : "",
        };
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
        var content = await storage.OpenReadAsync(path, null, Token);
        return Encoding.UTF8.GetString(await BytesAsync(content));
    }

    /// <summary>The bytes read, the content disposed (its session given back) before the next call.</summary>
    private async Task<byte[]> BytesAsync(RemoteContent content)
    {
        await using (content)
        {
            using var bytes = new MemoryStream();
            await content.Stream.CopyToAsync(bytes, Token);
            return bytes.ToArray();
        }
    }

    [GeneratedRegex(@"SHA256:[0-9A-F:]{64,}")]
    private static partial Regex Fingerprint();
}
