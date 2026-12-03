using Otools.Net.Sfe.Core.Files.TextFiles;

namespace Otools.Net.Sfe.Core.Editing;

/// <summary>What saving an edited picture did, and its new file.</summary>
/// <param name="Outcome">Saved, or why not.</param>
/// <param name="Image">The new file, when saved as one.</param>
/// <param name="Message">Why it was not saved, for the person.</param>
/// <param name="Written">Saved over the original: what
/// <see cref="FileContent.OverwriteAsync(string, byte[], OverwriteRequest, CancellationToken)"/> answered.</param>
public sealed record EditedImageResult(
    EditedImageOutcome Outcome,
    EditedImage? Image = null,
    string? Message = null,
    OverwriteResult? Written = null
);
