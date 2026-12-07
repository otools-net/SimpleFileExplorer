using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;

namespace Otools.Net.Sfe.Core.Pictures.Design;

/// <summary>
/// The root <c>svg</c> element of a cleaned drawing (<see cref="SvgCleaner"/>): given the size it is drawn at (its
/// own shape, the longer side <see cref="RenderSide"/>), the <c>viewBox</c> its own size implies when it has none,
/// and a white rectangle under everything (a JPEG has no transparency: it would be black).
/// </summary>
internal static partial class SvgRoot
{
    /// <summary>The longer side the drawing is drawn at: more than a thumbnail needs, a small picture still.</summary>
    public const int RenderSide = 1024;

    /// <summary>The longest shape kept: a thinner drawing is drawn into this shape, centred.</summary>
    private const double MaxAspect = 8;

    /// <summary>
    /// Writes the root's attributes (the reader is on it), its <c>width</c>, <c>height</c> and <c>viewBox</c> set
    /// for drawing, the others as <see cref="SvgReferences.IsAllowedAttribute"/> allows.
    /// </summary>
    /// <returns>The size it is drawn at.</returns>
    public static (int Width, int Height) Write(XmlReader reader, XmlWriter writer)
    {
        var width = Length(reader.GetAttribute("width"));
        var height = Length(reader.GetAttribute("height"));
        var viewBox = EffectiveViewBox(reader);
        while (reader.MoveToNextAttribute())
        {
            var own = reader.NamespaceURI.Length == 0 && reader.LocalName is "width" or "height" or "viewBox";
            if (!own && SvgReferences.IsAllowedAttribute(reader))
                writer.WriteAttributeString(reader.Prefix, reader.LocalName, reader.NamespaceURI, reader.Value);
        }

        var aspect = viewBox is not null ? viewBox[2] / viewBox[3] : width / height ?? 1;
        aspect = Math.Clamp(double.IsFinite(aspect) && aspect > 0 ? aspect : 1, 1 / MaxAspect, MaxAspect);
        var size =
            aspect >= 1
                ? (RenderSide, Math.Max(1, (int)Math.Round(RenderSide / aspect)))
                : (Math.Max(1, (int)Math.Round(RenderSide * aspect)), RenderSide);
        writer.WriteAttributeString("width", Number(size.Item1));
        writer.WriteAttributeString("height", Number(size.Item2));
        if (viewBox is not null)
            writer.WriteAttributeString("viewBox", string.Join(' ', viewBox.Select(Number)));
        return size;
    }

    /// <summary>The white rectangle, first in the root: over its view box, else the whole drawing.</summary>
    public static void WriteBackground(XmlReader reader, XmlWriter writer)
    {
        var viewBox = EffectiveViewBox(reader);
        writer.WriteStartElement("rect", SvgCleaner.SvgNamespace);
        if (viewBox is null)
        {
            writer.WriteAttributeString("width", "100%");
            writer.WriteAttributeString("height", "100%");
        }
        else
        {
            writer.WriteAttributeString("x", Number(viewBox[0]));
            writer.WriteAttributeString("y", Number(viewBox[1]));
            writer.WriteAttributeString("width", Number(viewBox[2]));
            writer.WriteAttributeString("height", Number(viewBox[3]));
        }

        writer.WriteAttributeString("fill", "#fff");
        writer.WriteEndElement();
    }

    /// <summary>
    /// The root's <c>viewBox</c>, else the one its <c>width</c> and <c>height</c> imply; null without.
    /// </summary>
    private static double[]? EffectiveViewBox(XmlReader reader)
    {
        if (ViewBox(reader.GetAttribute("viewBox")) is { } viewBox)
            return viewBox;
        var width = Length(reader.GetAttribute("width"));
        var height = Length(reader.GetAttribute("height"));
        return width is { } w && height is { } h ? [0, 0, w, h] : null;
    }

    /// <summary>
    /// A length in user units (<c>120</c>, <c>120px</c>, <c>3cm</c>…); null for a percentage or nothing.
    /// </summary>
    private static double? Length(string? value)
    {
        var match = value is null ? null : LengthPattern().Match(value.Trim());
        if (match is not { Success: true })
            return null;
        var number = double.Parse(match.Groups["number"].Value, CultureInfo.InvariantCulture);
        var unit = match.Groups["unit"].Value.ToLowerInvariant() switch
        {
            "pt" => 4 / 3d,
            "pc" => 16,
            "mm" => 96 / 25.4,
            "cm" => 96 / 2.54,
            "in" => 96,
            _ => 1,
        };
        return number * unit is var length && double.IsFinite(length) && length > 0 ? length : null;
    }

    /// <summary>
    /// The four numbers of a <c>viewBox</c>; null when it isn't one with a positive width and height.
    /// </summary>
    private static double[]? ViewBox(string? value)
    {
        var parts = value?.Split([' ', ',', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        if (parts is not { Length: 4 })
            return null;
        var numbers = new double[4];
        for (var i = 0; i < 4; i++)
        {
            if (!double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out numbers[i]))
                return null;
            if (!double.IsFinite(numbers[i]))
                return null;
        }

        return numbers[2] > 0 && numbers[3] > 0 ? numbers : null;
    }

    private static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    [GeneratedRegex(
        @"^(?<number>[+]?(\d+\.?\d*|\.\d+)([eE][+-]?\d+)?)\s*(?<unit>px|pt|pc|mm|cm|in)?$",
        RegexOptions.IgnoreCase
    )]
    private static partial Regex LengthPattern();
}
