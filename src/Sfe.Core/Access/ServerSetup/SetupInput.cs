using Otools.Net.Sfe.Core.Options;

namespace Otools.Net.Sfe.Core.Access.ServerSetup;

/// <param name="Code">The setup code of the environment.</param>
/// <param name="UserName">The administrator's name.</param>
/// <param name="Password">The administrator's password.</param>
/// <param name="DisplayName">The name shown instead of the user name; null or empty for none.</param>
/// <param name="LibraryName">New name of the first library; empty keeps it.</param>
/// <param name="FastSignIn">
/// Sign the administrator in at once in the browser SFE opens when it starts (<see cref="SfeOptions.FastSignIn"/>):
/// for an app used on this computer alone.
/// </param>
public sealed record SetupInput(
    string? Code,
    string? UserName,
    string? Password,
    string? DisplayName = null,
    string? LibraryName = null,
    bool FastSignIn = false
);
