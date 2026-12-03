using Otools.Net.Sfe.Core.Access.Passwords;

namespace Otools.Net.Sfe.Tests.SigningIn;

/// <summary>The rules of a new password (<see cref="PasswordRules"/>, audit B3).</summary>
[TestClass]
public sealed class PasswordRulesTests
{
    [TestMethod]
    [DataRow("qwertyuiop")]
    [DataRow("QwertyUiop")]
    [DataRow("1234567890")]
    [DataRow(" unbelievable ")]
    public void TheCommonestPasswordsAreRefusedWhateverTheirCase(string password)
    {
        StringAssert.Contains(PasswordRules.Error(password, "alice", 8), "most used");
    }

    [TestMethod]
    public void TheAccountsOwnNameIsRefused()
    {
        StringAssert.Contains(PasswordRules.Error("Christopher-R", "christopher-r", 8), "account's name");
        Assert.IsNull(PasswordRules.Error("christopher-r's tent", "christopher-r", 8), "Containing it is fine");
    }

    [TestMethod]
    public void ALongUncommonPasswordIsTaken()
    {
        Assert.IsNull(PasswordRules.Error("blue hour at the hut", "alice", 12));
        StringAssert.Contains(PasswordRules.Error(new string('k', PasswordRules.MaxLength + 1), "alice", 8), "at most");
    }

    [TestMethod]
    public void AdministratorsNeedTheLongerMinimum()
    {
        Assert.AreEqual(12, PasswordRules.MinimumFor(administrator: true, minimum: 8, administratorMinimum: 12));
        Assert.AreEqual(8, PasswordRules.MinimumFor(administrator: false, minimum: 8, administratorMinimum: 12));
        Assert.AreEqual(16, PasswordRules.MinimumFor(true, 16, 12), "Never shorter than everyone's");
        StringAssert.Contains(PasswordRules.Error("tent-at-dusk", "alice", 14), "at least 14");
    }
}
