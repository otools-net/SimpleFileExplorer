namespace Otools.Net.Sfe.Core.Connections.Sftp;

/// <summary>
/// The server showed a key other than the one accepted (or none was accepted yet): nothing was sent to it.
/// <see cref="SftpProvider"/> tells the person what it showed at the sign-in, and that it changed afterwards.
/// </summary>
/// <param name="seen">The key shown: its type and fingerprint (<c>ssh-ed25519 SHA256:…</c>).</param>
public sealed class SftpHostKeyException(string seen) : Exception("The SFTP server's key is not the one accepted.")
{
    /// <summary>The key shown: its type and fingerprint.</summary>
    public string Seen { get; } = seen;
}
