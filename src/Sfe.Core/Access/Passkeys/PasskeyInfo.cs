namespace Otools.Net.Sfe.Core.Access.Passkeys;

/// <summary>A passkey of an account, as My account lists it.</summary>
/// <param name="Id">Its id.</param>
/// <param name="Name">The name the account gave it.</param>
/// <param name="Created">When it was added.</param>
/// <param name="LastUsed">When it last signed in; null: not since it was added.</param>
public sealed record PasskeyInfo(int Id, string Name, DateTime Created, DateTime? LastUsed);
