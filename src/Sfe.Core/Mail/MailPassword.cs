using Otools.Net.Sfe.Core.Access.ServerSetup;
using Otools.Net.Sfe.Core.Options.Email;

namespace Otools.Net.Sfe.Core.Mail;

/// <summary>
/// The SMTP password typed on the administration page: one file beside the setup code, protected
/// (<see cref="IMailPasswordProtector"/>) and readable by the server's account only. Never in <c>settings.json</c>
/// nor sent back: the page only learns whether one is set. A backup does not carry it; after a restore on another
/// computer (other keys) it reads as not set, and is typed again.
/// </summary>
public sealed class MailPassword(string path, IMailPasswordProtector protector)
{
    /// <summary>A password longer than this is not one.</summary>
    public const int MaxLength = 512;

    private readonly Lock _lock = new();
    private (bool Read, string? Password) _kept;

    /// <summary>The file the password is kept in.</summary>
    public string Path { get; } = path;

    /// <summary>
    /// The password used with <paramref name="options"/>: the configuration's (<c>Sfe:Mail:Password</c>), else the
    /// one typed on the page; null without either.
    /// </summary>
    /// <exception cref="IOException">The file cannot be read.</exception>
    public string? Of(MailOptions options) => string.IsNullOrEmpty(options.Password) ? Get() : options.Password;

    /// <summary>The password typed on the page; null when none was, or when it was protected with other keys.</summary>
    /// <exception cref="IOException">The file cannot be read.</exception>
    public string? Get()
    {
        lock (_lock)
        {
            if (!_kept.Read)
                _kept = (true, File.Exists(Path) ? protector.Unprotect(File.ReadAllText(Path).Trim()) : null);
            return _kept.Password;
        }
    }

    /// <exception cref="IOException">The folder is not writable.</exception>
    public void Set(string password)
    {
        lock (_lock)
        {
            SecretFiles.CreatePrivateDirectory(System.IO.Path.GetDirectoryName(Path)!);
            SecretFiles.WriteAllText(Path, protector.Protect(password));
            _kept = (true, password);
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
