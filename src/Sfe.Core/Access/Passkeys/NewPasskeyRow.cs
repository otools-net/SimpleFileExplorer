namespace Otools.Net.Sfe.Core.Access.Passkeys;

/// <summary>A checked passkey to keep for an account.</summary>
/// <param name="Made">What the authenticator made.</param>
/// <param name="Name">The name the account gave it.</param>
/// <param name="UserHandle">The account's id given to the authenticator.</param>
/// <param name="Transports">How the browser reaches the authenticator, comma-separated; null when it didn't
/// say.</param>
public sealed record NewPasskeyRow(NewPasskey Made, string? Name, byte[] UserHandle, string? Transports);
