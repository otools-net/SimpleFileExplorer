namespace Otools.Net.Sfe.Core.Options.Viewing;

/// <summary>The reading settings of one kind of text (<see cref="ReadingOptions"/>).</summary>
public sealed class ReadingProfileOptions
{
    /// <summary>The values <see cref="Font"/> may take.</summary>
    public static readonly IReadOnlyList<string> Fonts =
    [
        "literata",
        "atkinson",
        "jetbrains-mono",
        "system-serif",
        "system-sans",
        "system-mono",
        "custom",
    ];

    /// <summary>The values <see cref="LineHeight"/> may take.</summary>
    public static readonly IReadOnlyList<double> LineHeights = [1.2, 1.35, 1.5, 1.65, 1.8, 2];

    /// <summary>The values <see cref="Width"/> may take.</summary>
    public static readonly IReadOnlyList<int> Widths = [0, 60, 72, 80, 100, 120];

    /// <summary>The values <see cref="Padding"/> may take.</summary>
    public static readonly IReadOnlyList<int> Paddings = [0, 8, 16, 24, 32, 48, 64];

    /// <summary>The smallest <see cref="Size"/>.</summary>
    public const int MinSize = 10;

    /// <summary>The largest <see cref="Size"/>.</summary>
    public const int MaxSize = 32;

    /// <summary>
    /// <c>literata</c>, <c>atkinson</c>, <c>jetbrains-mono</c> (bundled), <c>system-serif</c>, <c>system-sans</c>,
    /// <c>system-mono</c> (the device's) or <c>custom</c> (<see cref="ReadingOptions.CustomFont"/>).
    /// </summary>
    public string Font { get; set; } = "system-mono";

    /// <summary>Text size in CSS pixels, 10 to 32.</summary>
    public int Size { get; set; } = 14;

    /// <summary>1.2, 1.35, 1.5, 1.65, 1.8 or 2.</summary>
    public double LineHeight { get; set; } = 1.5;

    /// <summary>Longest line in characters when lines wrap: 0 (the whole width), 60, 72, 80, 100 or 120.</summary>
    public int Width { get; set; }

    /// <summary>Room around the text in CSS pixels: 0, 8, 16, 24, 32, 48 or 64.</summary>
    public int Padding { get; set; } = 8;

    /// <summary>Long lines wrap at <see cref="Width"/>; off, they scroll.</summary>
    public bool Wrap { get; set; }

    /// <summary>The lines are numbered.</summary>
    public bool LineNumbers { get; set; } = true;

    /// <summary>A copy of these settings.</summary>
    public ReadingProfileOptions Copy() => (ReadingProfileOptions)MemberwiseClone();
}
