using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Otools.Net.Sfe.Api.Endpoints.Sharing;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Access.RightSets;
using Otools.Net.Sfe.Core.Collections;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Tests.Infrastructure;
using static Otools.Net.Sfe.Tests.Infrastructure.TokenClients;
using static Otools.Net.Sfe.Tests.Sharing.SharedCollectionTests;

namespace Otools.Net.Sfe.Tests.Sharing;

/// <summary>
/// Links to a collection against strangers (agents/docs/features/public-shares-security.md, A3.3): the owner's rights
/// and folder rules at each request; only the collection's owner shares it; a collection deleted ends its links; files
/// of other collections and of the library, and paths, never answer; ids guessed one by one give only the collection's.
/// </summary>
[TestClass]
public sealed class SharedCollectionSecurityTests : SharedTestBase
{
    [TestMethod]
    public async Task WhatGuestsSeeFollowsTheOwnersRightsNow()
    {
        var factory = Factory();
        var (admin, _) = await AdminAsync(factory);
        var users = await GroupAsync(admin, BuiltInGroup.Users, Token);
        await CreateUserAsync(admin, "bob", [users.Id], Token);
        users = await GroupAsync(admin, BuiltInGroup.Users, Token);
        var bob = Keep(await ApiClients.SignInAsync(factory, "bob", "bob-password", Token));
        var album = await new CollectionSteps(bob, Token).CreateAsync("Bob's", [Photo, Text]);
        var (made, guest) = await OpenedAsync(factory, new ShareClient(bob, Token), new() { Collection = album.Id });
        var photo = (await guest.ItemsAsync(made.Id)).Items.Single(i => i.Name == "photo.jpg").Path;

        await SetRuleAsync(admin, "Media", users.Id, FolderLevel.Hidden);
        var hidden = await guest.ItemsAsync(made.Id);
        var hiddenPhoto = await guest.StatusAsync(made.Id, GuestClient.Raw(photo));
        var hiddenSummary = await guest.OpenOkAsync(TokenOf(made));
        await SetRuleAsync(admin, "Media", users.Id, null);
        var shown = await guest.ItemsAsync(made.Id);
        await SetRightsAsync(admin, users, [.. users.Rights.Where(r => r != Rights.Share)]);
        var rightLost = await guest.StatusAsync(made.Id, "/items");
        await SetRightsAsync(admin, users, users.Rights);
        var rightBack = await guest.StatusAsync(made.Id, "/items");

        CollectionAssert.AreEqual(new[] { "RFile1.txt" }, Names(hidden), "A file the owner no longer sees leaves");
        Assert.AreEqual(1, hidden.Total);
        Assert.AreEqual(HttpStatusCode.NotFound, hiddenPhoto);
        Assert.AreEqual(1, hiddenSummary.ItemCount);
        CollectionAssert.AreEqual(new[] { "photo.jpg", "RFile1.txt" }, Names(shown));
        Assert.AreEqual(HttpStatusCode.NotFound, rightLost, "files.share lost: the link pauses");
        Assert.AreEqual(HttpStatusCode.OK, rightBack);
        Assert.IsNull((await RowAsync(factory, made.Id)).Ended);
    }

    [TestMethod]
    public async Task OnlyTheCollectionsOwnerSharesIt()
    {
        var factory = Factory();
        var (admin, _) = await AdminAsync(factory);
        var users = await GroupAsync(admin, BuiltInGroup.Users, Token);
        await CreateUserAsync(admin, "bob", [users.Id], Token);
        var bob = new ShareClient(Keep(await ApiClients.SignInAsync(factory, "bob", "bob-password", Token)), Token);
        var collections = new CollectionSteps(admin, Token);
        var mine = await collections.CreateAsync("Private", [Photo]);
        var ours = await collections.CreateAsync("Shared", [Photo], shared: true);

        var privateOne = await bob.TryCreateAsync(new PublicShareInput { Collection = mine.Id });
        var sharedOne = await bob.TryCreateAsync(new PublicShareInput { Collection = ours.Id });
        var unknown = await bob.TryCreateAsync(new PublicShareInput { Collection = 9999 });

        Assert.AreEqual(HttpStatusCode.NotFound, privateOne.Status, "Never said to exist");
        Assert.AreEqual(HttpStatusCode.BadRequest, sharedOne.Status);
        StringAssert.Contains(sharedOne.Body, "Only the person who made this collection");
        Assert.AreEqual(HttpStatusCode.NotFound, unknown.Status);
    }

    [TestMethod]
    public async Task ACollectionDeletedEndsItsLinksForGood()
    {
        var factory = Factory();
        var (admin, shares) = await AdminAsync(factory);
        var collections = new CollectionSteps(admin, Token);
        var first = await collections.CreateAsync("First", [Photo]);
        var second = await collections.CreateAsync("Second", [Text]);
        var (deleted, deletedGuest) = await OpenedAsync(factory, shares, new() { Collection = first.Id });
        var (gone, goneGuest) = await OpenedAsync(factory, shares, new() { Collection = second.Id }, "192.0.2.31");

        await collections.DeleteAsync(first.Id);
        var space = await SpaceServicesAsync(factory);
        await space.GetRequiredService<CollectionStore>().DeleteAsync(second.Id, Token);
        var deletedAnswer = await deletedGuest.StatusAsync(deleted.Id, "/items");
        var goneAnswer = await goneGuest.StatusAsync(gone.Id, "/items");
        using var reopened = await Guest(factory, "192.0.2.32").OpenAsync(TokenOf(deleted));

        Assert.AreEqual(HttpStatusCode.NotFound, deletedAnswer);
        Assert.AreEqual(HttpStatusCode.NotFound, goneAnswer);
        Assert.AreEqual(HttpStatusCode.NotFound, reopened.StatusCode);
        Assert.AreEqual(PublicShareEndReason.Deleted, (await RowAsync(factory, deleted.Id)).EndReason);
        Assert.AreEqual(PublicShareEndReason.Missing, (await RowAsync(factory, gone.Id)).EndReason, "Found gone");
    }

    [TestMethod]
    public async Task OtherFilesAndPathsNeverAnswer()
    {
        var factory = Factory();
        var (admin, shares) = await AdminAsync(factory);
        var collections = new CollectionSteps(admin, Token);
        var album = await collections.CreateAsync("Shown", [Photo]);
        var other = await collections.CreateAsync("Other", [Text, Episode]);
        var (made, guest) = await OpenedAsync(factory, shares, new() { Collection = album.Id });
        var (otherLink, otherGuest) = await OpenedAsync(factory, shares, new() { Collection = other.Id }, "192.0.2.41");
        var shown = (await guest.ItemsAsync(made.Id)).Items.Single().Path;
        var notInIt = (await otherGuest.ItemsAsync(otherLink.Id)).Items.Select(i => i.Path).ToList();
        var paths = new[] { Photo, "photo.jpg", "../RFile1.txt", $"{shown}/x", $"-{shown}", $" {shown}", $"{shown}.0" };

        foreach (var path in notInIt.Concat(paths))
        {
            var escaped = Uri.EscapeDataString(path);
            foreach (var route in new[] { "/items", "/raw", "/thumbnail", "/zip" })
            {
                using var response = await guest.GetAsync(made.Id, $"{route}?path={escaped}");
                Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode, $"{route} {path}");
                Assert.DoesNotContain("RFile1", await guest.TextAsync(response));
            }
        }
        Assert.AreEqual(HttpStatusCode.NotFound, await guest.StatusAsync(otherLink.Id, "/items"), "Not its pass");
    }

    [TestMethod]
    public async Task GuessingIdsGivesOnlyTheCollectionsFiles()
    {
        var factory = Factory();
        var (admin, shares) = await AdminAsync(factory);
        var album = await new CollectionSteps(admin, Token).CreateAsync("Two", [Photo, Text]);
        var (made, guest) = await OpenedAsync(factory, shares, new() { Collection = album.Id });

        var answered = new List<int>();
        for (var id = 0; id <= 60; id++)
        {
            if (await guest.StatusAsync(made.Id, $"/thumbnail?path={id}") != HttpStatusCode.NotFound)
                answered.Add(id);
            if (await guest.StatusAsync(made.Id, GuestClient.Raw($"{id}")) == HttpStatusCode.OK)
                answered.Add(id);
        }
        var listed = (await guest.ItemsAsync(made.Id)).Items.Select(i => int.Parse(i.Path)).ToList();

        CollectionAssert.IsSubsetOf(answered.Distinct().ToList(), listed);
        Assert.Contains(listed.Single(i => i != listed[0]), answered, "The text is read by its id");
    }
}
