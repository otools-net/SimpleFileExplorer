using Otools.Net.Sfe.Core.Access.ServerSetup;
using Otools.Net.Sfe.Core.Options.Accounts;

namespace Otools.Net.Sfe.Core.Access.SingleSignOn;

/// <summary>
/// The single sign-on client secret typed on the System page: one file beside the setup code, protected
/// (<see cref="IClientSecretProtector"/>) and readable by the server's account only. Never in <c>settings.json</c> nor
/// sent back: the page only learns whether one is set. A backup does not carry it; after a restore on another computer
/// (other keys) it reads as not set, and is typed again.
/// </summary>
public sealed class ClientSecret(string path, IClientSecretProtector protector)
{
    /// <summary>A secret longer than this is not one.</summary>
    public const int MaxLength = 512;

    private readonly Lock _lock = new();
    private (bool Read, string? Secret) _kept;

    /// <summary>The file the secret is kept in.</summary>
    public string Path { get; } = path;

    /// <summary>
    /// The secret used with <paramref name="options"/>: the configuration's (<c>Sfe:SingleSignOn:ClientSecret</c>),
    /// else the one typed on the page; null without either (a public client).
    /// </summary>
    /// <exception cref="IOException">The file cannot be read.</exception>
    public string? Of(SingleSignOnOptions options) =>
        string.IsNullOrEmpty(options.ClientSecret) ? Get() : options.ClientSecret;

    /// <summary>The secret typed on the page; null when none was, or when it was protected with other keys.</summary>
    /// <exception cref="IOException">The file cannot be read.</exception>
    public string? Get()
    {
        lock (_lock)
        {
            if (!_kept.Read)
                _kept = (true, File.Exists(Path) ? protector.Unprotect(File.ReadAllText(Path).Trim()) : null);
            return _kept.Secret;
        }
    }

    /// <exception cref="IOException">The folder is not writable.</exception>
    public void Set(string secret)
    {
        lock (_lock)
        {
            SecretFiles.CreatePrivateDirectory(System.IO.Path.GetDirectoryName(Path)!);
            SecretFiles.WriteAllText(Path, protector.Protect(secret));
            _kept = (true, secret);
        }
    }

    /// <exception cref="IOException">The file cannot be deleted.</exception>
    public void Remove()
    {
        lock (_lock)
        {
            File.Delete(Path);
            _kept = (true, null);
        }
    }
}
