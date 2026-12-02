namespace Otools.Net.Sfe.Core.Files.Compression;

/// <summary>
/// An archive that can't be read as asked: broken, split, protected by a password, past a limit, or using a method SFE
/// doesn't decompress. The message is for the person (no path, nothing of the server).
/// </summary>
/// <param name="message">What is wrong, for the person.</param>
/// <param name="inner">The failure behind it, if any.</param>
/// <param name="needsPassword">The archive, or the entry, is protected by a password that wasn't given (or is
/// wrong).</param>
public sealed class ArchiveException(string message, Exception? inner = null, bool needsPassword = false)
    : IOException(message, inner)
{
    /// <summary>
    /// The archive, or the entry, is protected by a password that wasn't given (or is wrong).
    /// </summary>
    public bool NeedsPassword { get; } = needsPassword;

    /// <summary>
    /// The entry sits too far into a solid block or a compressed tar: reaching it would unpack too much.
    /// </summary>
    public bool TooFar { get; init; }
}
