namespace Otools.Net.Sfe.Core.Editing;

/// <summary>Where a copy of an edited picture is saved.</summary>
public enum EditedImagePlace
{
    /// <summary>
    /// The folder for edited pictures (<c>Editor:OutputFolder</c>), under the original's own folders; next to the
    /// original when the setting is empty or the original is already in it.
    /// </summary>
    Output,

    /// <summary>Next to the original, with " (edited)" added to its name.</summary>
    Beside,
}
