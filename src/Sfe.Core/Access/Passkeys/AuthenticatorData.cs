using System.Buffers.Binary;

namespace Otools.Net.Sfe.Core.Access.Passkeys;

/// <summary>
/// What the authenticator itself says (WebAuthn §6.1): the hash of the RP ID it signed for, its flags, its signature
/// counter and, when a passkey is made, the new credential (its id and public key).
/// </summary>
public sealed record AuthenticatorData(
    byte[] RpIdHash,
    byte Flags,
    uint SignCount,
    Guid? Aaguid,
    byte[]? CredentialId,
    byte[]? PublicKey
)
{
    private const byte UserPresentFlag = 0x01;
    private const byte UserVerifiedFlag = 0x04;
    private const byte BackupEligibleFlag = 0x08;
    private const byte BackedUpFlag = 0x10;
    private const byte AttestedFlag = 0x40;
    private const byte ExtensionsFlag = 0x80;

    /// <summary>Someone touched or confirmed on the authenticator (UP).</summary>
    public bool UserPresent => (Flags & UserPresentFlag) != 0;

    /// <summary>The authenticator checked who it was: a PIN, a fingerprint, a face (UV).</summary>
    public bool UserVerified => (Flags & UserVerifiedFlag) != 0;

    /// <summary>
    /// The flags make sense: a credential can't be backed up (BS) when it may not be (BE).
    /// </summary>
    public bool FlagsConsistent => (Flags & BackedUpFlag) == 0 || (Flags & BackupEligibleFlag) != 0;

    /// <summary>The bytes an authenticator sent; <see cref="FormatException"/> when they don't read as such.</summary>
    public static AuthenticatorData Parse(byte[] bytes)
    {
        if (bytes.Length < 37)
            throw new FormatException("The authenticator data is too short.");
        var flags = bytes[32];
        var count = BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(33, 4));
        var position = 37;
        Guid? aaguid = null;
        byte[]? credentialId = null;
        byte[]? publicKey = null;
        if ((flags & AttestedFlag) != 0)
            (aaguid, credentialId, publicKey, position) = ReadCredential(bytes, position);
        if ((flags & ExtensionsFlag) != 0)
        {
            // Extensions are not used, only checked to be one CBOR map.
            var extensions = new CborDecoder(bytes.AsMemory(position));
            if (extensions.Read() is not Dictionary<object, object?>)
                throw new FormatException("The authenticator's extensions are not a map.");
            position += extensions.Position;
        }
        if (position != bytes.Length)
            throw new FormatException("Bytes follow the authenticator data.");
        return new AuthenticatorData(bytes[..32], flags, count, aaguid, credentialId, publicKey);
    }

    private static (Guid?, byte[], byte[], int) ReadCredential(byte[] bytes, int position)
    {
        if (bytes.Length < position + 18)
            throw new FormatException("The new credential's data is too short.");
        var aaguid = new Guid(bytes.AsSpan(position, 16), bigEndian: true);
        var length = BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(position + 16, 2));
        position += 18;
        if (length is 0 or > Data.Passkey.MaxCredentialIdLength || bytes.Length < position + length)
            throw new FormatException("The new credential's id is missing or too long.");
        var credentialId = bytes[position..(position + length)];
        position += length;

        var key = new CborDecoder(bytes.AsMemory(position));
        key.Read();
        if (key.Position > Data.Passkey.MaxPublicKeyLength)
            throw new FormatException("The new credential's public key is too long.");
        var publicKey = bytes[position..(position + key.Position)];
        return (aaguid == Guid.Empty ? null : aaguid, credentialId, publicKey, position + key.Position);
    }
}
