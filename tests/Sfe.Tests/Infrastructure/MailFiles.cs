using MimeKit;

namespace Otools.Net.Sfe.Tests.Infrastructure;

/// <summary>
/// Reads the <c>.eml</c> files the folder mail sender writes. The server renames each file once it is whole, but on
/// Windows another program (the virus scanner) may still hold a new file for a moment: the read is tried again for a
/// few seconds before it fails.
/// </summary>
public static class MailFiles
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    /// <summary>The message in <paramref name="file"/>, once the file can be opened.</summary>
    public static async Task<MimeMessage> LoadAsync(string file, CancellationToken cancellationToken)
    {
        var until = DateTime.UtcNow + Patience;
        while (true)
        {
            try
            {
                return await MimeMessage.LoadAsync(file, cancellationToken);
            }
            catch (IOException) when (DateTime.UtcNow < until && File.Exists(file))
            {
                await Task.Delay(50, cancellationToken);
            }
        }
    }
}
