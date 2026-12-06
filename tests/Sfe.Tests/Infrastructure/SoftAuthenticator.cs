using System.Buffers.Binary;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace Otools.Net.Sfe.Tests.Infrastructure;

/// <summary>
/// A passkey authenticator and its browser, in software (agents/docs/features/passkeys.md): makes an ES256 or RS256
/// key pair when asked to create, signs challenges when asked to get, and answers as a browser's
/// <c>PublicKeyCredential.toJSON()</c> would, with attestation "none". Its fields change what it answers, so that
/// tests can send what a faulty or hostile browser would.
/// </summary>
public sealed class SoftAuthenticator : IDisposable
{
    private readonly ECDsa? _ec;
    private readonly RSA? _rsa;

    /// <param name="origin">The page's origin the browser reports.</param>
    /// <param name="rpId">The site the authenticator signs for.</param>
    /// <param name="rsa">An RS256 key instead of ES256.</param>
    public SoftAuthenticator(string origin, string rpId, bool rsa = false)
    {
        Origin = origin;
        RpId = rpId;
        if (rsa)
            _rsa = RSA.Create(2048);
        else
            _ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    }

    public string Origin { get; set; }

    public string RpId { get; set; }

    /// <summary>The authenticator verifies its user (UV).</summary>
    public bool UserVerified { get; set; } = true;

    /// <summary>The signature counter sent next; 0: the authenticator keeps none.</summary>
    public uint Counter { get; set; }

    /// <summary>Added to the counter at each signature (0: a synced passkey, always 0).</summary>
    public uint CounterStep { get; set; }

    /// <summary>The ceremony type written in the client data; null: the right one.</summary>
    public string? TypeOverride { get; set; }

    public byte[] CredentialId { get; } = RandomNumberGenerator.GetBytes(16);

    /// <summary>The account's handle the server gave when the passkey was made.</summary>
    public byte[]? UserHandle { get; set; }

    /// <summary>Answers <c>navigator.credentials.create()</c> with <paramref name="options"/> (the server's).</summary>
    public JsonObject Create(JsonObject options)
    {
        UserHandle = Base64Url.DecodeFromChars(options["user"]!["id"]!.GetValue<string>());
        var clientData = ClientData(TypeOverride ?? "webauthn.create", options["challenge"]!.GetValue<string>());
        var authenticatorData = AuthenticatorData(attested: true);
        var attestation = TestCbor.Encode(
            new Dictionary<object, object?>
            {
                ["fmt"] = "none",
                ["attStmt"] = new Dictionary<object, object?>(),
                ["authData"] = authenticatorData,
            }
        );
        return Credential(
            new JsonObject
            {
                ["clientDataJSON"] = Base64Url.EncodeToString(clientData),
                ["attestationObject"] = Base64Url.EncodeToString(attestation),
                ["transports"] = new JsonArray("internal", "hybrid"),
            }
        );
    }

    /// <summary>Answers <c>navigator.credentials.get()</c> with <paramref name="options"/> (the server's).</summary>
    public JsonObject Get(JsonObject options)
    {
        var clientData = ClientData(TypeOverride ?? "webauthn.get", options["challenge"]!.GetValue<string>());
        var authenticatorData = AuthenticatorData(attested: false);
        var signed = authenticatorData.Concat(SHA256.HashData(clientData)).ToArray();
        var signature = _ec is not null
            ? _ec.SignData(signed, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence)
            : _rsa!.SignData(signed, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return Credential(
            new JsonObject
            {
                ["clientDataJSON"] = Base64Url.EncodeToString(clientData),
                ["authenticatorData"] = Base64Url.EncodeToString(authenticatorData),
                ["signature"] = Base64Url.EncodeToString(signature),
                ["userHandle"] = UserHandle is null ? null : Base64Url.EncodeToString(UserHandle),
            }
        );
    }

    private JsonObject Credential(JsonObject response) =>
        new()
        {
            ["id"] = Base64Url.EncodeToString(CredentialId),
            ["rawId"] = Base64Url.EncodeToString(CredentialId),
            ["type"] = "public-key",
            ["response"] = response,
        };

    private byte[] ClientData(string type, string challenge) =>
        Encoding.UTF8.GetBytes(
            new JsonObject
            {
                ["type"] = type,
                ["challenge"] = challenge,
                ["origin"] = Origin,
                ["crossOrigin"] = false,
            }.ToJsonString()
        );

    private byte[] AuthenticatorData(bool attested)
    {
        using var data = new MemoryStream();
        data.Write(SHA256.HashData(Encoding.UTF8.GetBytes(RpId)));
        var flags = 0x01 | (UserVerified ? 0x04 : 0) | (attested ? 0x40 : 0);
        data.WriteByte((byte)flags);
        Span<byte> counter = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(counter, Counter);
        data.Write(counter);
        Counter += CounterStep;
        if (attested)
        {
            data.Write(new byte[16]);
            Span<byte> length = stackalloc byte[2];
            BinaryPrimitives.WriteUInt16BigEndian(length, (ushort)CredentialId.Length);
            data.Write(length);
            data.Write(CredentialId);
            data.Write(CoseKey());
        }
        return data.ToArray();
    }

    private byte[] CoseKey()
    {
        if (_ec is not null)
        {
            var point = _ec.ExportParameters(false).Q;
            return TestCbor.Encode(
                new Dictionary<object, object?>
                {
                    [1] = 2,
                    [3] = -7,
                    [-1] = 1,
                    [-2] = point.X,
                    [-3] = point.Y,
                }
            );
        }
        var rsa = _rsa!.ExportParameters(false);
        return TestCbor.Encode(
            new Dictionary<object, object?>
            {
                [1] = 3,
                [3] = -257,
                [-1] = rsa.Modulus,
                [-2] = rsa.Exponent,
            }
        );
    }

    public void Dispose()
    {
        _ec?.Dispose();
        _rsa?.Dispose();
    }
}
