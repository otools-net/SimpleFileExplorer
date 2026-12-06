using Otools.Net.Sfe.Core.Access.Sharing;
using Otools.Net.Sfe.Core.Access.TokensAndLinks;

namespace Otools.Net.Sfe.Tests.Sharing;

/// <summary>
/// The token of a public share: 43 characters, its lookup and its secret's hash read back, nothing else.
/// </summary>
[TestClass]
public sealed class PublicShareTokenTests
{
    [TestMethod]
    public void ANewTokenIsReadBackAsItsLookupAndItsSecretsHash()
    {
        var (lookup, secret, hash) = PublicShareToken.New();
        var token = PublicShareToken.Of(lookup, secret);

        Assert.IsTrue(PublicShareToken.TryParse(token, out var readLookup, out var readHash));
        Assert.AreEqual(43, token.Length);
        Assert.AreEqual(lookup, readLookup);
        Assert.IsTrue(PublicShareToken.Matches(readHash, hash));
        Assert.IsFalse(PublicShareToken.Matches(PublicShareToken.NoHash, hash));
    }

    [TestMethod]
    public void TwoTokensNeverShareALookupOrASecret()
    {
        var first = PublicShareToken.New();
        var second = PublicShareToken.New();

        Assert.AreNotEqual(first.Lookup, second.Lookup);
        Assert.AreNotEqual(first.Secret, second.Secret);
    }

    [TestMethod]
    public void AnythingNotInTheFormIsRefused()
    {
        var (lookup, secret, _) = PublicShareToken.New();
        var token = PublicShareToken.Of(lookup, secret);
        var accessToken = AccessTokenSecret.New().Token;

        foreach (
            var presented in new[]
            {
                null,
                "",
                token[..42],
                token + "A",
                token[..42] + "*",
                "*" + token[1..],
                accessToken,
            }
        )
        {
            Assert.IsFalse(PublicShareToken.TryParse(presented, out _, out _), presented);
        }
    }
}
