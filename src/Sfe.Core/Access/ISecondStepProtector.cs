namespace Otools.Net.Sfe.Core.Access;

/// <summary>Protects second-step secrets with the server's keys (the API's Data Protection, its own purpose).</summary>
public interface ISecondStepProtector
{
    string Protect(byte[] secret);

    /// <summary>The secret; null when it can't be read (the keys changed: a restore without them).</summary>
    byte[]? Unprotect(string protectedSecret);
}
