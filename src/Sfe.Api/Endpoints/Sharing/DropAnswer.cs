using Otools.Net.Sfe.Core.Files.ChunkedUploads;

namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>
/// What a guest's upload through a drop link did (<see cref="SharedDrops"/>), for the route to answer.
/// </summary>
/// <param name="Outcome">Done, or why not.</param>
/// <param name="Upload">The upload as it is now (done, or at another offset); null otherwise.</param>
/// <param name="Message">Why it was refused, for the guest: never a path of the library.</param>
internal sealed record DropAnswer(DropOutcome Outcome, UploadInfo? Upload = null, string? Message = null)
{
    public static DropAnswer Gone { get; } = new(DropOutcome.Gone);

    public static DropAnswer Busy { get; } = new(DropOutcome.Busy);

    public static DropAnswer Full { get; } = new(DropOutcome.Full);

    public static DropAnswer Damaged { get; } = new(DropOutcome.Damaged);

    public static DropAnswer Done(UploadInfo? upload) => new(DropOutcome.Done, upload);

    public static DropAnswer Elsewhere(UploadInfo upload) => new(DropOutcome.Elsewhere, upload);

    public static DropAnswer Invalid(string message) => new(DropOutcome.Invalid, Message: message);

    public static DropAnswer NoRoom(string message) => new(DropOutcome.NoRoom, Message: message);

    public static DropAnswer TooLarge(string name, long maxBytes) =>
        new(
            DropOutcome.TooLarge,
            Message: $"“{name}” is larger than the {SizeOf(maxBytes)} that a file can have on this link."
        );

    /// <summary>A size as people read it: MB, else KB, else bytes (whole numbers).</summary>
    private static string SizeOf(long bytes)
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        return bytes switch
        {
            >= 1024 * 1024 => $"{(bytes / (1024 * 1024)).ToString("N0", culture)} MB",
            >= 1024 => $"{(bytes / 1024).ToString("N0", culture)} KB",
            _ => $"{bytes} bytes",
        };
    }
}
