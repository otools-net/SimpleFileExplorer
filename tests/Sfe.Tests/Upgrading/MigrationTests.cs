using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Otools.Net.Sfe.Api.Endpoints.Installing;
using Otools.Net.Sfe.Api.Maintenance;
using Otools.Net.Sfe.Api.Security;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Upgrades;
using Otools.Net.Sfe.Tests.Infrastructure;

namespace Otools.Net.Sfe.Tests.Upgrading;

/// <summary>
/// The update of an install to the running version (<see cref="MigrationCoordinator"/>, the update page's routes) and
/// backups (<see cref="Otools.Net.Sfe.Core.Backup.BackupWriter"/>).
/// </summary>
[TestClass]
public sealed class MigrationTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private TestLibrary _library = null!;
    private readonly List<IDisposable> _disposables = [];

    public TestContext TestContext { get; set; } = null!;

    [TestInitialize]
    public void Initialize() => _library = new TestLibrary();

    [TestCleanup]
    public void Cleanup()
    {
        foreach (var disposable in Enumerable.Reverse(_disposables))
            disposable.Dispose();
        _library.Dispose();
    }

    [TestMethod]
    public async Task ANewInstallRecordsItsVersionAndOpens()
    {
        var factory = Factory();
        var client = ApiClients.Create(factory);
        // Nothing due: only who has the setup code (or a session) is told the versions (VersionDisclosureTests).
        client.DefaultRequestHeaders.Add(MigrationEndpoints.SetupCodeHeader, TestLibrary.SetupCode);

        var info = await MigrationAsync(client);
        await ApiClients.SetUpAsync(factory, TestContext.CancellationToken);

        Assert.AreEqual(MigrationStatus.None, info.Status);
        Assert.AreEqual(MigrationCoordinator.AppVersion.ToString(), info.DatabaseVersion);
        Assert.IsEmpty(info.Changes);
        Assert.AreEqual(MigrationCoordinator.AppVersion.ToString(), StoredVersion());
    }

    [TestMethod]
    public async Task AnInstallOfAnEarlierVersionStaysClosedAndUntouchedUntilTheUpdateIsConfirmed()
    {
        TestLibrary.RequireSqlite();
        await InstallAsync("1.35.0");
        // A per-library setting in the server's file: a regular start moves it to the library (a change to wait for).
        await File.WriteAllTextAsync(
            _library.SettingsPath,
            """{ "scan": { "excludedFolders": ["Media"] } }""",
            TestContext.CancellationToken
        );
        var before = Fingerprint();

        var factory = Factory();
        var visitor = ApiClients.Create(factory);
        var info = await MigrationAsync(visitor);
        using var config = await visitor.GetAsync($"{V1}/config", TestContext.CancellationToken);
        using var setup = await visitor.GetAsync($"{V1}/setup", TestContext.CancellationToken);
        using var signIn = await visitor.PostAsJsonAsync(
            $"{V1}/session/login",
            new { userName = ApiClients.AdminName, password = ApiClients.AdminPassword },
            TestContext.CancellationToken
        );
        using var wrong = await visitor.PostAsJsonAsync(
            $"{V1}/migration",
            new MigrationInput("not-the-setup-code"),
            TestContext.CancellationToken
        );
        var after = Fingerprint();

        Assert.AreEqual(MigrationStatus.Required, info.Status);
        Assert.AreEqual("1.35.0", info.DatabaseVersion);
        Assert.IsTrue(info.CodeConfigured);
        CollectionAssert.Contains(
            info.Changes.Select(c => c.Version).ToList(),
            MigrationCoordinator.AppVersion.ToString()
        );
        CollectionAssert.Contains(info.Changes.Select(c => c.Version).ToList(), "1.36.0");
        CollectionAssert.DoesNotContain(
            info.Changes.Select(c => c.Version).ToList(),
            "1.35.0",
            "Only the versions after the installed one"
        );
        Assert.AreEqual("Added", info.Changes.Single(c => c.Version == "1.36.0").Sections[0].Title);
        foreach (var refused in new[] { config, setup, signIn })
        {
            Assert.AreEqual(HttpStatusCode.ServiceUnavailable, refused.StatusCode);
            StringAssert.Contains(
                await refused.Content.ReadAsStringAsync(TestContext.CancellationToken),
                "migration-required"
            );
        }
        Assert.AreEqual(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.AreEqual(before, after, "Neither the database nor the settings file changed");
        Assert.AreEqual("1.35.0", StoredVersion());
    }

    [TestMethod]
    public async Task WithoutAConfiguredCodeTheUpdateIsConfirmedWithTheOneTheServerMade()
    {
        TestLibrary.RequireSqlite();
        await InstallAsync("1.40.0");
        var factory = ApiClients.CreateFactory(_library, settings => settings["Sfe:Setup:Code"] = "");
        _disposables.Add(factory);
        var visitor = ApiClients.Create(factory);

        var info = await MigrationAsync(visitor);
        var code = (
            await File.ReadAllTextAsync(
                Path.Combine(_library.BasePath, "setup-code.txt"),
                TestContext.CancellationToken
            )
        ).Trim();
        using var started = await visitor.PostAsJsonAsync(
            $"{V1}/migration",
            new MigrationInput(code),
            TestContext.CancellationToken
        );

        Assert.AreEqual(MigrationStatus.Required, info.Status);
        Assert.IsTrue(info.CodeConfigured);
        Assert.IsTrue(info.CodeGenerated);
        Assert.AreEqual(
            HttpStatusCode.OK,
            started.StatusCode,
            await started.Content.ReadAsStringAsync(TestContext.CancellationToken)
        );
    }

    [TestMethod]
    public async Task TheConfirmedUpdateBringsTheInstallUpAndOpensIt()
    {
        TestLibrary.RequireSqlite();
        await InstallAsync(null);
        await File.WriteAllTextAsync(
            _library.SettingsPath,
            """{ "scan": { "excludedFolders": ["Media"] } }""",
            TestContext.CancellationToken
        );

        var factory = Factory();
        var waiting = await MigrationAsync(ApiClients.Create(factory));
        await ApiClients.MigrateAsync(factory, TestContext.CancellationToken);
        var done = await MigrationAsync(ApiClients.Create(factory), TestLibrary.SetupCode);
        var admin = await ApiClients.SignInAsync(
            factory,
            ApiClients.AdminName,
            ApiClients.AdminPassword,
            TestContext.CancellationToken
        );
        using var config = await admin.GetAsync($"{V1}/config", TestContext.CancellationToken);
        using var again = await admin.PostAsJsonAsync(
            $"{V1}/migration",
            new MigrationInput(TestLibrary.SetupCode),
            TestContext.CancellationToken
        );
        // Nothing else was saved: the emptied file is removed.
        var file = File.Exists(_library.SettingsPath)
            ? JsonNode.Parse(await File.ReadAllTextAsync(_library.SettingsPath, TestContext.CancellationToken))
            : null;

        Assert.AreEqual(MigrationStatus.Required, waiting.Status);
        Assert.IsNull(waiting.DatabaseVersion, "Installs before 1.37.0 have no version recorded");
        Assert.IsGreaterThan(
            5,
            waiting.Changes.Count,
            "Every version of the changelog is listed when the installed one is unknown"
        );
        Assert.AreEqual(MigrationStatus.None, done.Status);
        CollectionAssert.Contains(
            done.Log.ToList(),
            $"The install now belongs to SFE {MigrationCoordinator.AppVersion}."
        );
        Assert.IsEmpty(
            (await MigrationAsync(ApiClients.Create(factory))).Log,
            "The log names folders: not without the setup code"
        );
        Assert.IsEmpty((await MigrationAsync(ApiClients.Create(factory), "not-the-setup-code")).Log);
        Assert.AreEqual(MigrationCoordinator.AppVersion.ToString(), StoredVersion());
        Assert.AreEqual(HttpStatusCode.OK, config.StatusCode, "The app opens, with the sessions of before");
        Assert.AreEqual(HttpStatusCode.BadRequest, again.StatusCode, "Nothing more to update");
        Assert.IsNull(file?["scan"]?["excludedFolders"], "The settings moved as at a regular start");
    }

    [TestMethod]
    public async Task TheUpdateMovesTheCachesToTheNewLayout()
    {
        TestLibrary.RequireSqlite();
        await InstallAsync("1.39.0");
        var photo = _library.FullPath("Media/photo.jpg");
        var old = Path.Combine(
            _library.ThumbnailPath,
            Otools.Net.Sfe.Core.Thumbnails.ThumbnailService.Hash(Path.GetDirectoryName(photo)!),
            Otools.Net.Sfe.Core.Thumbnails.ThumbnailService.Hash(Path.GetFileName(photo)) + ".bin"
        );
        Directory.CreateDirectory(Path.GetDirectoryName(old)!);
        await File.WriteAllBytesAsync(old, [0xFF, 0xD8, 0xFF, 0x01], TestContext.CancellationToken);
        File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddDays(1));

        var factory = Factory();
        await ApiClients.MigrateAsync(factory, TestContext.CancellationToken);
        var done = await MigrationAsync(ApiClients.Create(factory), TestLibrary.SetupCode);
        var admin = await ApiClients.SignInAsync(
            factory,
            ApiClients.AdminName,
            ApiClients.AdminPassword,
            TestContext.CancellationToken
        );
        using var thumbnail = await admin.GetAsync($"{V1}/thumbnails/Media/photo.jpg", TestContext.CancellationToken);

        Assert.AreEqual(MigrationStatus.None, done.Status);
        Assert.IsTrue(
            done.Log.Any(line => line.StartsWith("1.40.0: ", StringComparison.Ordinal)),
            string.Join("\n", done.Log)
        );
        Assert.IsFalse(File.Exists(old));
        Assert.AreEqual(
            HttpStatusCode.OK,
            thumbnail.StatusCode,
            "The moved thumbnail is found at its new place (no ffmpeg run)"
        );
        CollectionAssert.AreEqual(
            new byte[] { 0xFF, 0xD8, 0xFF, 0x01 },
            await thumbnail.Content.ReadAsByteArrayAsync(TestContext.CancellationToken)
        );
    }

    [TestMethod]
    public async Task ASessionOfTheEarlierVersionCanStillUpdateAnInstallWithoutItsNewTables()
    {
        TestLibrary.RequireSqlite();
        // A browser still signed in to 2.0.0, whose database had no Passkeys table yet (read by the second step).
        string cookie;
        await using (var first = ApiClients.CreateFactory(_library))
        {
            await ApiClients.SetUpAsync(first, TestContext.CancellationToken);
            cookie = await SessionCookieAsync(first);
        }
        await InstallAsync("2.0.0", "DROP TABLE \"Passkeys\"");

        var factory = Factory();
        var browser = ApiClients.Create(factory);
        browser.DefaultRequestHeaders.Add("Cookie", cookie);
        var waiting = await MigrationAsync(browser);
        using var started = await browser.PostAsJsonAsync(
            $"{V1}/migration",
            new MigrationInput(TestLibrary.SetupCode),
            TestContext.CancellationToken
        );
        Assert.AreEqual(
            HttpStatusCode.OK,
            started.StatusCode,
            await started.Content.ReadAsStringAsync(TestContext.CancellationToken)
        );
        var timeout = DateTime.UtcNow.AddSeconds(60);
        MigrationInfo done;
        while ((done = await MigrationAsync(browser, TestLibrary.SetupCode)).Status == MigrationStatus.Running)
        {
            Assert.IsLessThan(timeout, DateTime.UtcNow, "The update takes too long");
            await Task.Delay(50, TestContext.CancellationToken);
        }
        using var config = await browser.GetAsync($"{V1}/config", TestContext.CancellationToken);

        Assert.AreEqual(MigrationStatus.Required, waiting.Status);
        Assert.AreEqual(MigrationStatus.None, done.Status, done.Error);
        Assert.AreEqual(HttpStatusCode.OK, config.StatusCode, "The session goes on after the update");
    }

    /// <summary>The cookies of a sign-in as the administrator, as a browser keeps them across a restart.</summary>
    private async Task<string> SessionCookieAsync(WebApplicationFactory<Program> factory)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Add(RequestGuard.Header, "1");
        using var response = await client.PostAsJsonAsync(
            $"{V1}/session/login",
            new { userName = ApiClients.AdminName, password = ApiClients.AdminPassword },
            TestContext.CancellationToken
        );
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        return string.Join("; ", response.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0]));
    }

    [TestMethod]
    public async Task AnInstallOfALaterVersionIsNeverUpdated()
    {
        TestLibrary.RequireSqlite();
        await InstallAsync("99.0.0");

        var factory = Factory();
        var client = ApiClients.Create(factory);
        var info = await MigrationAsync(client);
        using var start = await client.PostAsJsonAsync(
            $"{V1}/migration",
            new MigrationInput(TestLibrary.SetupCode),
            TestContext.CancellationToken
        );
        using var config = await client.GetAsync($"{V1}/config", TestContext.CancellationToken);

        Assert.AreEqual(MigrationStatus.Newer, info.Status);
        Assert.IsEmpty(info.Changes);
        Assert.AreEqual(HttpStatusCode.BadRequest, start.StatusCode);
        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, config.StatusCode);
        Assert.AreEqual("99.0.0", StoredVersion());
    }

    [TestMethod]
    public async Task TheUpdatePageMakesABackupWithTheSetupCodeDownloadedOnce()
    {
        TestLibrary.RequireSqlite();
        await InstallAsync("1.36.0");
        await File.WriteAllTextAsync(
            _library.SettingsPath,
            """{ "scan": { "excludedFolders": ["Media"] } }""",
            TestContext.CancellationToken
        );
        var before = Fingerprint();
        var client = ApiClients.Create(Factory());

        using var refused = await client.PostAsJsonAsync(
            $"{V1}/migration/backup",
            new MigrationInput("wrong-code-0000"),
            TestContext.CancellationToken
        );
        using var made = await client.PostAsJsonAsync(
            $"{V1}/migration/backup",
            new MigrationInput(TestLibrary.SetupCode),
            TestContext.CancellationToken
        );
        // Else the link is read from a problem: no Url, and "/" downloads the client's page.
        Assert.AreEqual(
            HttpStatusCode.OK,
            made.StatusCode,
            await made.Content.ReadAsStringAsync(TestContext.CancellationToken)
        );
        var link = (await made.Content.ReadFromJsonAsync<BackupLink>(Json, TestContext.CancellationToken))!;
        using var download = await client.GetAsync("/" + link.Url, TestContext.CancellationToken);
        var zip = await download.Content.ReadAsByteArrayAsync(TestContext.CancellationToken);
        using var twice = await client.GetAsync("/" + link.Url, TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, download.StatusCode);
        Assert.AreEqual("application/zip", download.Content.Headers.ContentType?.MediaType);
        StringAssert.StartsWith(link.FileName, "SFE-backup-");
        Assert.AreEqual(link.Size, zip.LongLength);
        Assert.AreEqual(HttpStatusCode.NotFound, twice.StatusCode);
        AssertBackup(zip, "1.36.0");
        Assert.AreEqual(before, Fingerprint(), "Backing up changes nothing");
    }

    [TestMethod]
    public async Task ABackupOnPostgresNamesEachDatabaseToSaveWithPgDump()
    {
        if (!TestLibrary.IsPostgres)
            Assert.Inconclusive("PostgreSQL only (SFE_TEST_POSTGRES).");
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, TestContext.CancellationToken);
        using (
            var created = await admin.PostAsJsonAsync(
                $"{V1}/tenants",
                new TenantInput("Other", Slug: "other", Root: _library.FullPath("Media")),
                Json,
                TestContext.CancellationToken
            )
        )
        {
            Assert.AreEqual(HttpStatusCode.Created, created.StatusCode);
        }
        await File.WriteAllTextAsync(
            _library.SettingsPath,
            """{ "player": { "seekSeconds": 25 } }""",
            TestContext.CancellationToken
        );

        using var backup = await admin.GetAsync($"{V1}/system/backup", TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, backup.StatusCode);
        using var archive = new ZipArchive(
            new MemoryStream(await backup.Content.ReadAsByteArrayAsync(TestContext.CancellationToken))
        );
        var entries = archive.Entries.Select(e => e.FullName).ToList();
        using var reader = new StreamReader(archive.GetEntry("README.txt")!.Open());
        var readme = await reader.ReadToEndAsync(TestContext.CancellationToken);
        JsonNode manifest;
        using (var stream = archive.GetEntry("manifest.json")!.Open())
            manifest = JsonNode.Parse(stream)!;
        var databases = manifest["databases"]!.AsArray();

        Assert.IsFalse(entries.Any(e => e.StartsWith("databases/", StringComparison.Ordinal)), "no data in the zip");
        CollectionAssert.Contains(entries, "config/settings.json");
        Assert.HasCount(2, databases);
        Assert.IsTrue(databases.All(d => d!["provider"]!.GetValue<string>() == "postgres"));
        CollectionAssert.AreEquivalent(
            new[] { _library.PostgresDatabase, _library.PostgresDatabase + "_other" },
            databases.Select(d => d!["database"]!.GetValue<string>()).ToList()
        );
        StringAssert.Contains(readme, "pg_dump");
    }

    [TestMethod]
    public async Task AdministratorsDownloadABackupOfEveryLibraryAndTheConfiguration()
    {
        TestLibrary.RequireSqlite();
        var factory = Factory();
        var admin = await ApiClients.SetUpAsync(factory, TestContext.CancellationToken);
        using (
            var created = await admin.PostAsJsonAsync(
                $"{V1}/tenants",
                new TenantInput("Other", Slug: "other", Root: _library.FullPath("Media")),
                Json,
                TestContext.CancellationToken
            )
        )
        {
            Assert.AreEqual(
                HttpStatusCode.Created,
                created.StatusCode,
                await created.Content.ReadAsStringAsync(TestContext.CancellationToken)
            );
        }

        await File.WriteAllTextAsync(
            _library.SettingsPath,
            """{ "player": { "seekSeconds": 25 } }""",
            TestContext.CancellationToken
        );
        await File.WriteAllTextAsync(
            Path.Combine(_library.BasePath, "installation.json"),
            """{ "Urls": "http://*:5181" }""",
            TestContext.CancellationToken
        );

        using var backup = await admin.GetAsync($"{V1}/system/backup", TestContext.CancellationToken);
        var zip = await backup.Content.ReadAsByteArrayAsync(TestContext.CancellationToken);
        using var visitor = await ApiClients
            .Create(factory)
            .GetAsync($"{V1}/system/backup", TestContext.CancellationToken);
        using var migrationBackup = await admin.PostAsJsonAsync(
            $"{V1}/migration/backup",
            new MigrationInput(TestLibrary.SetupCode),
            TestContext.CancellationToken
        );

        Assert.AreEqual(HttpStatusCode.OK, backup.StatusCode);
        StringAssert.StartsWith(backup.Content.Headers.ContentDisposition?.FileName?.Trim('"'), "SFE-backup-");
        var entries = AssertBackup(zip, MigrationCoordinator.AppVersion.ToString());
        CollectionAssert.Contains(entries, "databases/tenants/other.db", "Every library's index");
        CollectionAssert.Contains(entries, "config/installation.json", "What the installation page saved");
        Assert.AreEqual(HttpStatusCode.Unauthorized, visitor.StatusCode);
        Assert.AreEqual(
            HttpStatusCode.BadRequest,
            migrationBackup.StatusCode,
            "The setup code backs up only while an update waits"
        );
    }

    [TestMethod]
    public void VersionsCompareAsSemanticVersions()
    {
        Assert.IsTrue(Parse("1.10.0") > Parse("1.9.3"));
        Assert.IsTrue(Parse("1.3.0-beta.1") < Parse("1.3.0"));
        Assert.IsTrue(Parse("2.0.0") > Parse("1.99.99"));
        Assert.AreEqual(0, Parse("1.2.3+abcdef").CompareTo(Parse("1.2.3")));
        Assert.IsTrue(Parse("2.0.0-rc.9") < Parse("2.0.0-rc.10"), "Numeric parts compare as numbers");
        Assert.IsTrue(Parse("2.0.0-rc") < Parse("2.0.0-rc.1"), "Fewer parts first");
        Assert.IsTrue(Parse("2.0.0-beta.2") < Parse("2.0.0-rc.1"));
        Assert.IsTrue(Parse("2.0.0-rc.1") < Parse("2.0.0-rc.a"), "Numbers before words");
        Assert.IsTrue(Parse("2.0.0-rc.2") < Parse("2.0.0"));
        Assert.IsFalse(SemanticVersion.TryParse("1.2", out _));
        Assert.IsFalse(SemanticVersion.TryParse("1.2.x", out _));
        Assert.IsFalse(SemanticVersion.TryParse(null, out _));
    }

    [TestMethod]
    public void TheChangelogIsReadByVersionAndSection()
    {
        var entries = Changelog.Parse(
            """
            # Changelog

            Intro text.

            ## Unreleased

            ### Added

            - Not in a version yet (the edge branch).

            ## 1.2.0

            ### Added

            - One `thing`,
              continued on the next line.
            - Another.

            ### Fixed

            - A bug.

            ## 1.1.0

            ### Changed

            - Something.

            ## 1.0.0

            ### Added

            - The start.
            """
        );
        var between = Changelog.Between(entries, Parse("1.0.0"), Parse("1.1.5"));

        CollectionAssert.AreEqual(new[] { "1.2.0", "1.1.0", "1.0.0" }, entries.Select(e => e.Version).ToList());
        Assert.AreEqual("One `thing`, continued on the next line.", entries[0].Sections[0].Items[0]);
        CollectionAssert.AreEqual(new[] { "Added", "Fixed" }, entries[0].Sections.Select(s => s.Title).ToList());
        CollectionAssert.AreEqual(new[] { "1.1.0" }, between.Select(e => e.Version).ToList());
        Assert.HasCount(3, Changelog.Between(entries, null, Parse("1.2.0")));
    }

    [TestMethod]
    public void TheShippedChangelogHasTheRunningVersion()
    {
        var files = OlderChangelogs().Append(Path.Combine(RepositoryRoot, "CHANGELOG.md"));
        var entries = files.SelectMany(f => Changelog.Parse(File.ReadAllText(f))).ToList();
        var newest = Changelog.Between(entries, null, MigrationCoordinator.AppVersion);

        Assert.AreEqual(
            MigrationCoordinator.AppVersion.ToString(),
            newest[0].Version,
            "Each version bump adds its section to CHANGELOG.md"
        );
        Assert.IsTrue(entries.All(e => SemanticVersion.TryParse(e.Version, out _) && e.Sections.Count > 0));
        Assert.AreEqual(entries.Count, entries.Select(e => e.Version).Distinct().Count(), "A version in two files");
    }

    [TestMethod]
    public void TheChangelogFilesHoldOneMajorVersionEach()
    {
        // changelog/1.x.md holds the 1.x versions only; CHANGELOG.md the newer ones (and Unreleased).
        var older = OlderChangelogs();
        Assert.IsNotEmpty(older);
        var newestOlder = 0;
        foreach (var file in older)
        {
            var major = int.Parse(Path.GetFileName(file).Split('.')[0], CultureInfo.InvariantCulture);
            Assert.IsTrue(MajorsIn(file).All(m => m == major), $"{file} holds another major version");
            newestOlder = Math.Max(newestOlder, major);
        }
        Assert.IsTrue(MajorsIn(Path.Combine(RepositoryRoot, "CHANGELOG.md")).All(m => m > newestOlder));
    }

    private static string RepositoryRoot => Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..");

    private static string[] OlderChangelogs() => Directory.GetFiles(Path.Combine(RepositoryRoot, "changelog"), "*.md");

    private static IEnumerable<int> MajorsIn(string file) =>
        Changelog
            .Parse(File.ReadAllText(file))
            .Select(e => SemanticVersion.TryParse(e.Version, out var v) ? v.Major : -1);

    /// <summary>
    /// An install as an earlier version left it: set up and stopped, its recorded version replaced (null: none, as
    /// before 1.37.0, whose databases have no ServerProperties table).
    /// </summary>
    /// <param name="version">The version recorded.</param>
    /// <param name="older">SQL taking out what came after that version; the install is then set up already.</param>
    private async Task InstallAsync(string? version, string? older = null)
    {
        if (older is null)
        {
            await using var factory = ApiClients.CreateFactory(_library);
            await ApiClients.SetUpAsync(factory, TestContext.CancellationToken);
        }

        await using var connection = new SqliteConnection(_library.ConnectionString);
        await connection.OpenAsync(TestContext.CancellationToken);
        await using var command = connection.CreateCommand();
        if (older is not null)
        {
            command.CommandText = older;
            await command.ExecuteNonQueryAsync(TestContext.CancellationToken);
        }
        command.CommandText = version is null
            ? $"DROP TABLE \"{AccessDbContext.ServerPropertiesTable}\""
            : $"UPDATE \"{AccessDbContext.ServerPropertiesTable}\" SET Value = $version WHERE Key = "
                + $"'{ServerProperty.VersionKey}'";
        command.Parameters.AddWithValue("$version", version ?? "");
        await command.ExecuteNonQueryAsync(TestContext.CancellationToken);
        // Folds the write-ahead log into the file, so that the file alone says what the database holds.
        command.CommandText = "PRAGMA wal_checkpoint(TRUNCATE)";
        await command.ExecuteNonQueryAsync(TestContext.CancellationToken);
    }

    private string? StoredVersion()
    {
        using var db = _library.AccessContext();
        return db
            .ServerProperties.AsNoTracking()
            .Where(p => p.Key == ServerProperty.VersionKey)
            .Select(p => p.Value)
            .SingleOrDefault();
    }

    /// <summary>What the database (its tables, their rows) and the settings file hold.</summary>
    private string Fingerprint()
    {
        using var connection = new SqliteConnection(_library.ConnectionString + ";Mode=ReadOnly;Pooling=False");
        connection.Open();
        var text = new System.Text.StringBuilder();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT type, name, sql FROM sqlite_master ORDER BY type, name";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                text.AppendLine(
                    $"{reader.GetString(0)} {reader.GetString(1)} {(reader.IsDBNull(2) ? "" : reader.GetString(2))}"
                );
            }
        }

        foreach (
            var table in new[]
            {
                "Tenants",
                "Users",
                "Groups",
                "GroupRights",
                "TenantSettings",
                AccessDbContext.ServerPropertiesTable,
            }
        )
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"SELECT * FROM \"{table}\"";
            try
            {
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    text.AppendLine(
                        table
                            + ": "
                            + string.Join(
                                "|",
                                Enumerable
                                    .Range(0, reader.FieldCount)
                                    .Select(i => reader.IsDBNull(i) ? "null" : reader.GetValue(i).ToString())
                            )
                    );
                }
            }
            catch (SqliteException)
            {
                text.AppendLine(table + ": none");
            }
        }

        if (File.Exists(_library.SettingsPath))
            text.AppendLine(File.ReadAllText(_library.SettingsPath));
        return Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text.ToString())));
    }

    /// <summary>
    /// The zip's manifest, its database (a SQLite file with the accounts) and settings file; answers its entries.
    /// </summary>
    private List<string> AssertBackup(byte[] zip, string version)
    {
        using var archive = new ZipArchive(new MemoryStream(zip));
        var entries = archive.Entries.Select(e => e.FullName).ToList();
        CollectionAssert.Contains(entries, "manifest.json");
        CollectionAssert.Contains(entries, "README.txt");
        CollectionAssert.Contains(entries, "config/settings.json");
        CollectionAssert.Contains(entries, "databases/index.db");

        using (var manifest = archive.GetEntry("manifest.json")!.Open())
            Assert.AreEqual(version, JsonNode.Parse(manifest)!["version"]!.GetValue<string>());

        var copy = Path.Combine(_library.BasePath, $"restored-{Guid.NewGuid():N}.db");
        archive.GetEntry("databases/index.db")!.ExtractToFile(copy);
        using (var connection = new SqliteConnection($"Data Source={copy};Pooling=False;Mode=ReadOnly"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM Users";
            Assert.AreEqual(1L, command.ExecuteScalar(), "The administrator is in the copy");
        }

        return entries;
    }

    [TestMethod]
    public async Task TheReasonOfAnErrorIsToldOnlyWithTheSetupCode()
    {
        TestLibrary.RequireSqlite();
        // Not a database: the server cannot read its install's version, and says why in the provider's words.
        await File.WriteAllTextAsync(
            _library.DatabasePath,
            "this is not a database, whatever its name",
            TestContext.CancellationToken
        );
        var visitor = ApiClients.Create(Factory());

        var anonymous = await MigrationAsync(visitor);
        var wrongCode = await MigrationAsync(visitor, "not-the-setup-code");
        var withCode = await MigrationAsync(visitor, TestLibrary.SetupCode);

        Assert.AreEqual(MigrationStatus.Unavailable, anonymous.Status);
        Assert.AreEqual(MigrationEndpoints.ErrorWithoutCode, anonymous.Error);
        Assert.AreEqual(MigrationEndpoints.ErrorWithoutCode, wrongCode.Error);
        Assert.AreNotEqual(MigrationEndpoints.ErrorWithoutCode, withCode.Error);
        Assert.IsFalse(string.IsNullOrWhiteSpace(withCode.Error));
    }

    /// <param name="code">The setup code, sent as the update page does once it is typed; none: any visitor.</param>
    private async Task<MigrationInfo> MigrationAsync(HttpClient client, string? code = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{V1}/migration");
        if (code is not null)
            request.Headers.Add(MigrationEndpoints.SetupCodeHeader, code);
        using var response = await client.SendAsync(request, TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<MigrationInfo>(Json, TestContext.CancellationToken))!;
    }

    private WebApplicationFactory<Program> Factory()
    {
        var factory = ApiClients.CreateFactory(_library);
        _disposables.Add(factory);
        return factory;
    }

    private static SemanticVersion Parse(string text) =>
        SemanticVersion.TryParse(text, out var version) ? version : throw new FormatException(text);
}
