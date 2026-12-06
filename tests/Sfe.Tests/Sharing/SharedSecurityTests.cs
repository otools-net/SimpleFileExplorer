using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Otools.Net.Sfe.Api.Endpoints.FolderRights;
using Otools.Net.Sfe.Api.Endpoints.Sharing;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;

namespace Otools.Net.Sfe.Tests.Sharing;

/// <summary>
/// The guests' routes of public shares against strangers (agents/docs/features/public-shares-security.md): a link that
/// ended, expired or was paused (shares off, the owner's right or folder lost, the owner disabled or out of the space);
/// paths leaving the target; another share's id with this pass; a signed-in visitor; Local mode; guessing tokens and
/// passwords; the headers of every answer; content that could run.
/// </summary>
[TestClass]
public sealed class SharedSecurityTests : SharedTestBase
{
    [TestMethod]
    public async Task AnEndedExpiredOrChangedShareAnswersAsUnknown()
    {
        var factory = Factory();
        var (_, shares) = await AdminAsync(factory);
        var (ended, endedGuest) = await OpenedAsync(factory, shares, new PublicShareInput { Path = "Media" });
        var (expired, expiredGuest) = await OpenedAsync(factory, shares, new PublicShareInput { Path = "ChildDir" });
        var (moved, movedGuest) = await OpenedAsync(factory, shares, new PublicShareInput { Path = "SpecialDir" });
        var (locked, lockedGuest) = await OpenedAsync(factory, shares, new PublicShareInput { Path = "RepeatedDir" });

        Assert.AreEqual(HttpStatusCode.NoContent, await shares.EndAsync(ended.Id));
        await UpdateRowAsync(factory, expired.Id, row => row.Expires = DateTime.UtcNow.AddMinutes(-1));
        await shares.ChangeAsync(moved.Id, new PublicShareUpdate { NewAddress = true });
        await shares.ChangeAsync(locked.Id, new PublicShareUpdate { Password = "blue-river-7" });

        using var endedAnswer = await endedGuest.GetAsync(ended.Id, "/items");
        using var reopened = await Guest(factory, "192.0.2.99").OpenAsync(TokenOf(ended));
        Assert.AreEqual(HttpStatusCode.NotFound, endedAnswer.StatusCode);
        StringAssert.Contains(await endedGuest.TextAsync(endedAnswer), "share-gone");
        Assert.AreEqual(HttpStatusCode.NotFound, reopened.StatusCode, "Its link opens nothing");
        Assert.AreEqual(HttpStatusCode.NotFound, await expiredGuest.StatusAsync(expired.Id, "/items"));
        Assert.AreEqual(HttpStatusCode.NotFound, await movedGuest.StatusAsync(moved.Id, "/items"), "Old pass");
        Assert.AreEqual(HttpStatusCode.NotFound, await lockedGuest.StatusAsync(locked.Id, "/items"), "New password");
        using var oldLink = await Guest(factory, "192.0.2.98").OpenAsync(TokenOf(moved));
        Assert.AreEqual(HttpStatusCode.NotFound, oldLink.StatusCode, "The old address opens nothing");
    }

    [TestMethod]
    public async Task ALinkStopsWhileItsOwnerMayNoLongerShareAndWorksAgainAfter()
    {
        var factory = Factory();
        var (admin, _) = await AdminAsync(factory);
        var users = await GroupAsync(admin, BuiltInGroup.Users, Token);
        var bob = await CreateUserAsync(admin, "bob", [users.Id], Token);
        users = await GroupAsync(admin, BuiltInGroup.Users, Token);
        Assert.Contains(Rights.Share, users.Rights, "Users share by default once shares are on");
        var bobShares = new ShareClient(
            Keep(await ApiClients.SignInAsync(factory, "bob", "bob-password", Token)),
            Token
        );
        var (made, guest) = await OpenedAsync(factory, bobShares, new PublicShareInput { Path = "Media" });
        async Task<HttpStatusCode> NowAsync() => await guest.StatusAsync(made.Id, GuestClient.Raw("photo.jpg"));

        var before = await NowAsync();
        await SetSharesAsync(admin, false);
        var sharesOff = await NowAsync();
        await SetSharesAsync(admin, true);
        var sharesOn = await NowAsync();

        await SetRightsAsync(admin, users, [.. users.Rights.Where(r => r != Rights.Share)]);
        var rightLost = await NowAsync();
        await SetRightsAsync(admin, users, users.Rights);
        var rightBack = await NowAsync();

        await SetRuleAsync(admin, "Media", users.Id, FolderLevel.Hidden);
        var hidden = await NowAsync();
        await SetRuleAsync(admin, "Media", users.Id, null);
        var shown = await NowAsync();

        await PutUserAsync(admin, bob.Id, new UserInput("bob", Disabled: true, GroupIds: [users.Id]));
        var disabled = await NowAsync();
        await PutUserAsync(admin, bob.Id, new UserInput("bob", GroupIds: [users.Id]));
        var enabled = await NowAsync();
        await PutUserAsync(admin, bob.Id, new UserInput("bob", GroupIds: []));
        var outOfTheSpace = await NowAsync();

        Assert.AreEqual(HttpStatusCode.OK, before);
        Assert.AreEqual(HttpStatusCode.NotFound, sharesOff, "Shares turned off in the space");
        Assert.AreEqual(HttpStatusCode.OK, sharesOn, "The pass works again once they are on");
        Assert.AreEqual(HttpStatusCode.NotFound, rightLost, "files.share lost");
        Assert.AreEqual(HttpStatusCode.OK, rightBack);
        Assert.AreEqual(HttpStatusCode.NotFound, hidden, "A folder rule made later");
        Assert.AreEqual(HttpStatusCode.OK, shown);
        Assert.AreEqual(HttpStatusCode.NotFound, disabled, "The owner's account disabled");
        Assert.AreEqual(HttpStatusCode.OK, enabled);
        Assert.AreEqual(HttpStatusCode.NotFound, outOfTheSpace, "The owner no longer in the space");
        Assert.IsNull((await RowAsync(factory, made.Id)).Ended, "Paused, never ended");
    }

    [TestMethod]
    public async Task ATargetFoundGoneEndsTheShareForGood()
    {
        var factory = Factory();
        var (_, shares) = await AdminAsync(factory);
        var (made, guest) = await OpenedAsync(factory, shares, new PublicShareInput { Path = "RFile1.txt" });

        File.Delete(Library.FullPath("RFile1.txt"));
        var gone = await guest.StatusAsync(made.Id);
        Library.AddFile("RFile1.txt", 10);
        var madeAgain = await guest.StatusAsync(made.Id, GuestClient.Raw(""));
        var row = await RowAsync(factory, made.Id);

        Assert.AreEqual(HttpStatusCode.NotFound, gone);
        Assert.AreEqual(HttpStatusCode.NotFound, madeAgain, "A new file under the old name is never given");
        Assert.AreEqual(PublicShareEndReason.Missing, row.EndReason);
    }

    [TestMethod]
    [DataRow("../RFile1.txt")]
    [DataRow("..\\RFile1.txt")]
    [DataRow("ChildDir/../../RFile1.txt")]
    [DataRow("/RFile1.txt")]
    [DataRow("RDFile1.txt/../../RFile1.txt")]
    [DataRow("RDFile1.txt::$DATA")]
    [DataRow("C:/Windows/win.ini")]
    [DataRow("\\\\server\\share\\x")]
    [DataRow("%2e%2e/RFile1.txt")]
    [DataRow("../.sfe")]
    [DataRow("RDFile1.txt\0")]
    public async Task APathLeavingTheTargetIsNotFound(string path)
    {
        var factory = Factory();
        var (_, shares) = await AdminAsync(factory);
        var (made, guest) = await OpenedAsync(factory, shares, new PublicShareInput { Path = "RepeatedDir" });
        var escaped = Uri.EscapeDataString(path);

        foreach (var route in new[] { "/items", "/raw", "/thumbnail", "/zip" })
        {
            using var response = await guest.GetAsync(made.Id, $"{route}?path={escaped}");
            Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode, $"{route} {path}");
            Assert.DoesNotContain("RFile1", await guest.TextAsync(response));
        }
    }

    [TestMethod]
    public async Task ALinkInsideTheSharedFolderLeadingOutIsNotFollowed()
    {
        var factory = Factory();
        var (_, shares) = await AdminAsync(factory);
        if (!TryLinkFolder("RepeatedDir/Out", "ChildDir"))
            Assert.Inconclusive("Links can't be made here.");
        try
        {
            var (made, guest) = await OpenedAsync(factory, shares, new PublicShareInput { Path = "RepeatedDir" });

            var listing = await guest.StatusAsync(made.Id, "/items?path=Out");
            var file = await guest.StatusAsync(made.Id, GuestClient.Raw("Out/AFile1.txt"));
            var zip = await guest.StatusAsync(made.Id, "/zip?path=Out");
            using var whole = await guest.GetAsync(made.Id, "/zip");
            using var archive = new System.IO.Compression.ZipArchive(await whole.Content.ReadAsStreamAsync(Token));
            var note = archive.GetEntry(Core.Files.ZipArchives.Archives.LeftOutEntry);
            using var reader = new StreamReader(note!.Open());
            var noteText = await reader.ReadToEndAsync(Token);

            Assert.AreEqual(HttpStatusCode.NotFound, listing);
            Assert.AreEqual(HttpStatusCode.NotFound, file);
            Assert.AreEqual(HttpStatusCode.NotFound, zip);
            Assert.IsFalse(
                archive.Entries.Any(e => e.FullName.StartsWith("RepeatedDir/Out/", StringComparison.Ordinal))
            );
            StringAssert.Contains(noteText, "RepeatedDir/Out", "Named from the share");
        }
        finally
        {
            Directory.Delete(Library.FullPath("RepeatedDir/Out"));
        }
    }

    [TestMethod]
    public async Task APassOpensItsOwnShareOnly()
    {
        var factory = Factory();
        var (_, shares) = await AdminAsync(factory);
        var mine = await shares.CreateAsync(new PublicShareInput { Path = "Media" });
        var other = await shares.CreateAsync(new PublicShareInput { Path = "ChildDir" });
        var browser = Keep(factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false }));
        browser.DefaultRequestHeaders.Add(Api.Security.RequestGuard.Header, "1");
        browser.DefaultRequestHeaders.Add(ApiClients.AddressHeader, "192.0.2.10");

        using var opened = await browser.PostAsJsonAsync(
            $"{Shared}/open",
            new SharedOpenInput { Token = TokenOf(mine) },
            Json,
            Token
        );
        var setCookie = string.Join(';', opened.Headers.GetValues("Set-Cookie"));
        var pass = setCookie.Split(';')[0].Split('=', 2)[1];
        var withoutPass = await StatusWithCookieAsync(browser, other.Id, null);
        var renamed = await StatusWithCookieAsync(browser, other.Id, $"sfe.share.{other.Id}={pass}");
        var forged = await StatusWithCookieAsync(browser, mine.Id, $"sfe.share.{mine.Id}=CfDJ8forged");
        var copied = await StatusWithCookieAsync(browser, mine.Id, $"sfe.share.{mine.Id}={pass}");

        StringAssert.StartsWith(setCookie, $"sfe.share.{mine.Id}=");
        StringAssert.Contains(setCookie, $"path=/api/v1/shared/{mine.Id}");
        StringAssert.Contains(setCookie, "samesite=strict");
        StringAssert.Contains(setCookie, "httponly");
        Assert.AreEqual(HttpStatusCode.NotFound, withoutPass, "Another share's id");
        Assert.AreEqual(HttpStatusCode.NotFound, renamed, "This pass under another share's name");
        Assert.AreEqual(HttpStatusCode.NotFound, forged);
        Assert.AreEqual(HttpStatusCode.OK, copied, "The pass is the key");
    }

    [TestMethod]
    public async Task ASignedInVisitorGetsNothingMoreThanAStranger()
    {
        var factory = Factory();
        var (admin, shares) = await AdminAsync(factory);
        var users = await GroupAsync(admin, BuiltInGroup.Users, Token);
        await CreateUserAsync(admin, "carol", [users.Id], Token);
        await SetRuleAsync(admin, "Media", users.Id, FolderLevel.Hidden);
        var made = await shares.CreateAsync(new PublicShareInput { Path = "ChildDir", ShowSubfolders = false });
        var carol = new GuestClient(
            Keep(await ApiClients.SignInAsync(factory, "carol", "carol-password", Token)),
            Token
        );

        var beforeOpening = await carol.StatusAsync(made.Id, "/items");
        var adminBeforeOpening = await new GuestClient(admin, Token).StatusAsync(made.Id, "/items");
        await carol.OpenOkAsync(TokenOf(made));
        var page = await carol.ItemsAsync(made.Id);
        using var otherSpace = new HttpRequestMessage(HttpMethod.Get, $"{Shared}/{made.Id}/items");
        otherSpace.Headers.Add("X-SFE-Tenant", "999");
        using var otherSpaceAnswer = await carol.Http.SendAsync(otherSpace, Token);
        var outOfTheShare = await carol.StatusAsync(made.Id, GuestClient.Raw("../Media/photo.jpg"));

        Assert.AreEqual(HttpStatusCode.NotFound, beforeOpening, "Her session opens no share");
        Assert.AreEqual(HttpStatusCode.NotFound, adminBeforeOpening, "Nor the server administrator's");
        Assert.HasCount(2, page.Items);
        Assert.AreEqual(HttpStatusCode.OK, otherSpaceAnswer.StatusCode, "The space comes from the share");
        Assert.AreEqual(HttpStatusCode.NotFound, outOfTheShare);
    }

    [TestMethod]
    public async Task ALocalServerAnswersNoShare()
    {
        var external = Factory();
        var (_, shares) = await AdminAsync(external);
        var made = await shares.CreateAsync(new PublicShareInput { Path = "Media" });
        await external.DisposeAsync();
        var local = Factory(settings => settings.Remove("Sfe:Mode"));

        using var here = ApiClients.CreateFrom(local, "127.0.0.1");
        using var opened = await new GuestClient(here, Token).OpenAsync(TokenOf(made));
        using var elsewhere = await Guest(local, "192.0.2.20").OpenAsync(TokenOf(made));

        Assert.AreEqual(HttpStatusCode.NotFound, opened.StatusCode, "On its own computer: no share");
        Assert.AreEqual(HttpStatusCode.Forbidden, elsewhere.StatusCode, "Elsewhere: Local mode's own answer");
    }

    [TestMethod]
    public async Task WrongTokensMakeTheAddressWaitAndAreLoggedWithoutTheirSecret()
    {
        var factory = Factory();
        var (_, shares) = await AdminAsync(factory);
        var made = await shares.CreateAsync(new PublicShareInput { Path = "Media" });
        var token = TokenOf(made);
        var wrong = token[..^4] + (token[^4..] == "AAAA" ? "BBBB" : "AAAA");

        var answers = new List<HttpStatusCode>();
        for (var i = 0; i < 5; i++)
            answers.Add(await OpenStatusAsync(factory, "192.0.2.30", wrong));
        for (var i = 1; i <= 5; i++)
            answers.Add(await OpenStatusAsync(factory, $"2001:db8:1:2::{i}", wrong));
        var blocked = await OpenStatusAsync(factory, "192.0.2.30", token);
        var sameNetwork = await OpenStatusAsync(factory, "2001:db8:1:2::99", token);
        var elsewhere = await OpenStatusAsync(factory, "192.0.2.31", token);
        var garbage = await OpenStatusAsync(factory, "192.0.2.32", "not*a token at all, not at all, no!");

        CollectionAssert.AreEqual(Enumerable.Repeat(HttpStatusCode.NotFound, 10).ToList(), answers);
        Assert.AreEqual(HttpStatusCode.TooManyRequests, blocked);
        Assert.AreEqual(HttpStatusCode.TooManyRequests, sameNetwork, "An IPv6 visitor counts as its /64");
        Assert.AreEqual(HttpStatusCode.OK, elsewhere);
        Assert.AreEqual(HttpStatusCode.NotFound, garbage);
        var log = await LogTextAsync(factory);
        StringAssert.Contains(log, token[..11], "The lookup part names the link");
        Assert.DoesNotContain(token[11..], log);
        Assert.DoesNotContain(wrong[11..], log);
    }

    [TestMethod]
    public async Task GuessingAPasswordWaitsWithoutLockingOutOtherGuests()
    {
        var factory = Factory();
        var (_, shares) = await AdminAsync(factory);
        var made = await shares.CreateAsync(new PublicShareInput { Path = "Media", Password = "blue-river-7" });
        var guesser = Guest(factory, "192.0.2.40");

        var answers = new List<HttpStatusCode>();
        for (var i = 0; i < 5; i++)
        {
            using var response = await guesser.OpenAsync(TokenOf(made), $"guess-number-{i}");
            answers.Add(response.StatusCode);
        }
        using var rightButWaiting = await guesser.OpenAsync(TokenOf(made), "blue-river-7");
        var otherGuest = await Guest(factory, "192.0.2.41").OpenOkAsync(TokenOf(made), "blue-river-7");

        CollectionAssert.AreEqual(Enumerable.Repeat(HttpStatusCode.Forbidden, 5).ToList(), answers);
        Assert.AreEqual(HttpStatusCode.TooManyRequests, rightButWaiting.StatusCode);
        Assert.AreEqual(made.Id, otherGuest.Id, "Another address still opens it");
        var log = await LogTextAsync(factory);
        StringAssert.Contains(log, $"share #{made.Id}");
        Assert.DoesNotContain("guess-number", log);
        Assert.DoesNotContain("blue-river-7", log);
    }

    [TestMethod]
    public async Task EveryAnswerCarriesTheSharesHeaders()
    {
        var factory = Factory(settings => settings["Sfe:DataServer"] = "https://data.example.org/{url}");
        var (_, shares) = await AdminAsync(factory);
        var (made, guest) = await OpenedAsync(factory, shares, new PublicShareInput { Path = "Media" });
        using var stranger = ApiClients.CreateFrom(factory, "192.0.2.50");

        var answers = new Dictionary<string, HttpResponseMessage>
        {
            ["summary"] = await guest.GetAsync(made.Id),
            ["items"] = await guest.GetAsync(made.Id, "/items"),
            ["raw"] = await guest.GetAsync(made.Id, GuestClient.Raw("Episode 2.mkv")),
            ["gone"] = await guest.GetAsync(made.Id, GuestClient.Raw("nothing.jpg")),
            ["unknown"] = await stranger.GetAsync($"{Shared}/123456/items", Token),
            ["open"] = await stranger.PostAsJsonAsync($"{Shared}/open", new SharedOpenInput { Token = "x" }, Token),
            ["page"] = await stranger.GetAsync("/share", Token),
        };
        try
        {
            foreach (var (name, answer) in answers)
            {
                Assert.AreEqual("noindex, nofollow", string.Join(',', answer.Headers.GetValues("X-Robots-Tag")), name);
                Assert.AreEqual(
                    "same-origin",
                    string.Join(',', answer.Headers.GetValues("Cross-Origin-Resource-Policy")),
                    name
                );
                Assert.AreEqual("same-origin", string.Join(',', answer.Headers.GetValues("Referrer-Policy")), name);
                StringAssert.Contains(answer.Headers.CacheControl?.ToString() ?? "", "private", name);
            }
            Assert.IsTrue(answers["items"].Headers.CacheControl is { NoStore: true, Private: true });
            Assert.AreEqual("private", answers["raw"].Headers.CacheControl?.ToString());
        }
        finally
        {
            foreach (var answer in answers.Values)
                answer.Dispose();
        }
    }

    [TestMethod]
    [DataRow("evil.html", "text/html")]
    [DataRow("evil.svg", "image/svg+xml")]
    [DataRow("evil.xml", "text/xml")]
    [DataRow("evil.js", "application/octet-stream")]
    [DataRow("polyglot.jpg.html", "text/html")]
    public async Task ContentThatCouldRunIsSandboxedAndDownloaded(string name, string type)
    {
        var factory = Factory();
        var (_, shares) = await AdminAsync(factory);
        File.WriteAllText(Library.FullPath($"Media/{name}"), "<script>fetch('api/v1/access/users')</script>");
        var (made, guest) = await OpenedAsync(factory, shares, new PublicShareInput { Path = "Media" });

        using var response = await guest.GetAsync(made.Id, GuestClient.Raw(name));
        using var asScript = new HttpRequestMessage(HttpMethod.Get, $"{Shared}/{made.Id}{GuestClient.Raw(name)}");
        asScript.Headers.Add("Sec-Fetch-Dest", "script");
        using var scriptAnswer = await guest.Http.SendAsync(asScript, Token);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual(type, response.Content.Headers.ContentType?.MediaType);
        Assert.AreEqual("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        StringAssert.Contains(string.Join(';', response.Headers.GetValues("Content-Security-Policy")), "sandbox");
        Assert.AreEqual("nosniff", string.Join(',', response.Headers.GetValues("X-Content-Type-Options")));
        Assert.AreEqual(HttpStatusCode.NotFound, scriptAnswer.StatusCode, "Never a script of a page");
    }

    private async Task<HttpStatusCode> OpenStatusAsync(
        WebApplicationFactory<Program> factory,
        string address,
        string token
    )
    {
        using var response = await Guest(factory, address).OpenAsync(token);
        return response.StatusCode;
    }

    private async Task<HttpStatusCode> StatusWithCookieAsync(HttpClient client, long id, string? cookie)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{Shared}/{id}/items");
        if (cookie is not null)
            request.Headers.Add("Cookie", cookie);
        using var response = await client.SendAsync(request, Token);
        return response.StatusCode;
    }

    private async Task SetRightsAsync(HttpClient admin, GroupInfo group, IReadOnlyList<string> rights)
    {
        using var response = await admin.PutAsJsonAsync(
            $"{V1}/access/groups/{group.Id}",
            new GroupInput(group.Name, Rights: rights, MemberIds: group.MemberIds),
            Json,
            Token
        );
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
    }

    private async Task SetRuleAsync(HttpClient admin, string path, int groupId, FolderLevel? level)
    {
        using var response = await admin.PutAsJsonAsync(
            $"{V1}/access/folder-rules",
            new FolderRuleChange(path, groupId, null, level),
            Json,
            Token
        );
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
    }

    private async Task PutUserAsync(HttpClient admin, int id, UserInput input)
    {
        using var response = await admin.PutAsJsonAsync($"{V1}/access/users/{id}", input, Json, Token);
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, await response.Content.ReadAsStringAsync(Token));
    }

    private bool TryLinkFolder(string link, string target)
    {
        var linkPath = Library.FullPath(link);
        try
        {
            if (!OperatingSystem.IsWindows())
            {
                Directory.CreateSymbolicLink(linkPath, Library.FullPath(target));
                return true;
            }
            using var process = System.Diagnostics.Process.Start(
                new System.Diagnostics.ProcessStartInfo(
                    "cmd.exe",
                    $"/c mklink /J \"{linkPath}\" \"{Library.FullPath(target)}\""
                )
                {
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                }
            )!;
            process.WaitForExit();
            return process.ExitCode == 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
