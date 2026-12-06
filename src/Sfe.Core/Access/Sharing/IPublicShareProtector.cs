namespace Otools.Net.Sfe.Core.Access.Sharing;

/// <summary>
/// Protects the secrets of public shares with the server's keys (the API's Data Protection, purpose
/// <c>Sfe.PublicShare.v1</c>), so that their owners can copy a link again.
/// </summary>
public interface IPublicShareProtector
{
    /// <summary>The secret, protected with the server's keys, to be stored.</summary>
    string Protect(string secret);

    /// <summary>The secret; null when it can't be read (the keys changed: a restore without them).</summary>
    string? Unprotect(string protectedSecret);
}
