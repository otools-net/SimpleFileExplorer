using System.Buffers.Text;
using Otools.Net.Sfe.Core.Access.Passkeys;

namespace Otools.Net.Sfe.Api.Endpoints.Sessions;

/// <summary>
/// A browser's <see cref="PasskeyCredential"/>, its base64url fields decoded and its client data read.
/// </summary>
/// <param name="Id">The credential's id.</param>
/// <param name="ClientDataJson">The browser's client data, as it was signed.</param>
/// <param name="Client">The client data, read.</param>
/// <param name="Response">The rest of the response, still base64url.</param>
internal sealed record PasskeyAnswer(
    byte[] Id,
    byte[] ClientDataJson,
    ClientData Client,
    PasskeyCredentialResponse Response
)
{
    /// <summary>The answer, or null when it lacks an id or client data that read as such.</summary>
    public static PasskeyAnswer? Of(PasskeyCredential? credential)
    {
        if (
            credential?.Response is not { } response
            || Bytes(credential.Id) is not { Length: > 0 and <= Core.Data.Passkey.MaxCredentialIdLength } id
            || Bytes(response.ClientDataJson) is not { Length: > 0 } clientData
        )
        {
            return null;
        }
        try
        {
            return new PasskeyAnswer(id, clientData, ClientData.Parse(clientData), response);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <summary>The assertion to check; null when the authenticator data or the signature is missing.</summary>
    public PasskeyAssertion? Assertion(bool userVerification) =>
        Bytes(Response.AuthenticatorData) is { Length: > 0 } data && Bytes(Response.Signature) is { Length: > 0 } sig
            ? new PasskeyAssertion(ClientDataJson, data, sig, userVerification)
            : null;

    /// <summary>The user handle the authenticator sent back; null when none.</summary>
    public byte[]? UserHandle => Bytes(Response.UserHandle);

    /// <summary>Base64url (padding or not) as bytes; null when missing or not base64url.</summary>
    public static byte[]? Bytes(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return null;
        try
        {
            return Base64Url.DecodeFromChars(text.TrimEnd('='));
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
