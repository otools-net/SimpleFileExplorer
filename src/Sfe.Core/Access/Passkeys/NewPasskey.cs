namespace Otools.Net.Sfe.Core.Access.Passkeys;

/// <summary>The credential an authenticator made, once its registration is checked.</summary>
/// <param name="CredentialId">The authenticator's id of it.</param>
/// <param name="PublicKey">Its public key (COSE).</param>
/// <param name="SignCount">The authenticator's signature counter (0: it keeps none).</param>
/// <param name="Aaguid">The authenticator's model; null when it didn't say.</param>
public sealed record NewPasskey(byte[] CredentialId, byte[] PublicKey, uint SignCount, Guid? Aaguid);
