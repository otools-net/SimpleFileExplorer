namespace Otools.Net.Sfe.Core.Branding;

/// <param name="Color">The accent of the theme (<c>#rrggbb</c>).</param>
/// <param name="TextColor">The text written on the accent (buttons): black or white, whichever reads better.</param>
/// <param name="Ratio">The contrast of <paramref name="Color"/> with the theme's surface, rounded to 2
/// decimals.</param>
/// <param name="Adjusted">The colour chosen didn't stand out enough on this theme: <paramref name="Color"/> is a
/// lighter (dark theme) or darker (light theme) shade of it.</param>
public sealed record AccentShade(string Color, string TextColor, double Ratio, bool Adjusted);
