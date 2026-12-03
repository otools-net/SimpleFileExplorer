using MimeKit;
using Otools.Net.Sfe.Core.Access.ServerSetup;
using Otools.Net.Sfe.Core.Options.Email;
using Otools.Net.Sfe.Core.Paths;

namespace Otools.Net.Sfe.Core.Mail;

/// <summary>
/// Writes each message as an <c>.eml</c> file to <see cref="MailOptions.Folder"/> (resolved against
/// <paramref name="root"/>, the content root): for tests and end-to-end runs, and for installs relaying mail by other
/// means. Written under another name first, then renamed: a reader of the folder never sees half a message. The
/// files hold codes: readable by the server's account only.
/// </summary>
public sealed class FolderMailSender(string root) : IMailSender
{
    /// <summary>The extension of the files written.</summary>
    public const string Extension = ".eml";

    private const string PartialExtension = ".partial";

    /// <inheritdoc/>
    public MailTransport Transport => MailTransport.Folder;

    /// <summary>The folder messages are written to with <paramref name="options"/>.</summary>
    public string FolderOf(MailOptions options) => Path.GetFullPath(LibraryPaths.ExpandHome(options.Folder), root);

    /// <inheritdoc/>
    public async Task SendAsync(MimeMessage message, MailOptions options, CancellationToken cancellationToken)
    {
        var folder = FolderOf(options);
        try
        {
            await WriteAsync(message, folder, cancellationToken);
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new MailSendException($"The server may not write to {folder}.", permanent: true, ex);
        }
        catch (IOException ex)
        {
            throw new MailSendException($"Cannot write the message to {folder}: {ex.Message}", permanent: false, ex);
        }
    }

    private static async Task WriteAsync(MimeMessage message, string folder, CancellationToken cancellationToken)
    {
        SecretFiles.CreatePrivateDirectory(folder);
        var name = Path.Combine(folder, $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}");
        await using (var file = SecretFiles.CreateNew(name + PartialExtension))
            await message.WriteToAsync(file, cancellationToken);
        File.Move(name + PartialExtension, name + Extension);
    }
}
