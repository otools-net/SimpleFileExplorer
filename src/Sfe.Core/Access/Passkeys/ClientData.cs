using System.Text.Json;

namespace Otools.Net.Sfe.Core.Access.Passkeys;

/// <summary>
/// What the browser says it asked the authenticator (WebAuthn §5.8.1, <c>clientDataJSON</c>): the ceremony, the
/// server's challenge, and the page's origin. The authenticator signs its hash, so none of it can be changed later.
/// </summary>
/// <param name="Type"><c>webauthn.create</c> or <c>webauthn.get</c>.</param>
/// <param name="Challenge">The challenge, base64url as the browser wrote it.</param>
/// <param name="Origin">The page's origin (<c>https://files.example.com</c>).</param>
/// <param name="CrossOrigin">The page was in a frame of another origin.</param>
public sealed record ClientData(string Type, string Challenge, string Origin, bool CrossOrigin)
{
    /// <summary>The type of a passkey being made.</summary>
    public const string Create = "webauthn.create";

    /// <summary>The type of a passkey signing in.</summary>
    public const string Get = "webauthn.get";

    /// <summary>The browser's JSON; <see cref="FormatException"/> when it lacks what every browser sends.</summary>
    public static ClientData Parse(byte[] json)
    {
        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 8 });
            var root = document.RootElement;
            return new ClientData(
                Text(root, "type"),
                Text(root, "challenge"),
                Text(root, "origin"),
                root.TryGetProperty("crossOrigin", out var cross) && cross.ValueKind == JsonValueKind.True
            );
        }
        catch (JsonException e)
        {
            throw new FormatException("The client data is not JSON.", e);
        }
    }

    private static string Text(JsonElement root, string name) =>
        root.ValueKind == JsonValueKind.Object
        && root.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()!
            : throw new FormatException($"The client data has no {name}.");
}
