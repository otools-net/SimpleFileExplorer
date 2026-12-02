namespace Otools.Net.Sfe.Core.Editing;

/// <summary>A picture the editor saved.</summary>
/// <param name="Path">The new file, relative to the library root.</param>
/// <param name="Width">Its width in pixels.</param>
/// <param name="Height">Its height in pixels.</param>
/// <param name="Size">Its size in bytes.</param>
public sealed record EditedImage(string Path, int Width, int Height, long Size);
