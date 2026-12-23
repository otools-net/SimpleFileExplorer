using System.Text;
using System.Xml;

namespace Otools.Net.Sfe.Core.Pictures.Design;

/// <summary>
/// A copy of an SVG drawing that can be drawn without reaching anything outside it: no scripts, no foreign content,
/// no reference to another file or address (<c>href</c>s other than <c>#id</c> and embedded PNG/JPEG pictures,
/// <c>url()</c>s other than <c>url(#id)</c>, <c>@import</c>, <c>xml:base</c>, processing instructions, DTDs), on a
/// white background, sized for its thumbnail. ffmpeg's librsvg reader draws it from its standard input, so a
/// relative reference has no folder to resolve against either. Bounded: file size, elements, nesting, uses.
/// </summary>
internal static class SvgCleaner
{
    public const string SvgNamespace = "http://www.w3.org/2000/svg";

    /// <summary>The largest SVG file drawn.</summary>
    public const int MaxFileBytes = 8 << 20;

    private const int MaxElements = 50_000;
    private const int MaxDepth = 256;

    /// <summary><c>use</c> elements at most: each one copies other elements when drawn.</summary>
    private const int MaxUses = 5_000;

    /// <summary>Elements left out with everything inside them.</summary>
    private static readonly HashSet<string> Refused = new(StringComparer.OrdinalIgnoreCase)
    {
        "script",
        "foreignObject",
        "iframe",
        "object",
        "embed",
        "video",
        "audio",
        "canvas",
        "handler",
        "listener",
        "font-face-uri",
    };

    /// <summary>
    /// The cleaned drawing and the size to draw it at; null when the file isn't an SVG drawing SFE draws.
    /// </summary>
    public static SvgDrawing? Clean(byte[] svg)
    {
        try
        {
            using var reader = XmlReader.Create(new MemoryStream(svg, writable: false), ReaderSettings());
            using var output = new MemoryStream();
            using (var writer = XmlWriter.Create(output, WriterSettings()))
            {
                if (new Copy(reader, writer).Run() is not { } size)
                    return null;
                writer.Flush();
                return new SvgDrawing(output.ToArray(), size.Width, size.Height);
            }
        }
        catch (Exception ex) when (ex is XmlException or InvalidOperationException or ArgumentException)
        {
            return null;
        }
    }

    private static XmlReaderSettings ReaderSettings() =>
        new()
        {
            // A DTD is skipped, never read: its entities stay undefined (a file using them is refused).
            DtdProcessing = DtdProcessing.Ignore,
            XmlResolver = null,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true,
            MaxCharactersInDocument = 2L * MaxFileBytes,
            MaxCharactersFromEntities = 1024,
        };

    private static XmlWriterSettings WriterSettings() =>
        new() { Encoding = new UTF8Encoding(false), NamespaceHandling = NamespaceHandling.OmitDuplicates };

    /// <summary>The elements and attributes copied, one pass over the reader.</summary>
    private sealed class Copy(XmlReader reader, XmlWriter writer)
    {
        private int _elements;
        private int _uses;
        private (int Width, int Height)? _size;

        public (int Width, int Height)? Run()
        {
            reader.MoveToContent();
            if (
                reader.NodeType != XmlNodeType.Element
                || reader.LocalName != "svg"
                || reader.NamespaceURI != SvgNamespace
            )
            {
                return null;
            }

            while (!reader.EOF)
            {
                if (!Step())
                    return null;
            }

            return _size;
        }

        /// <summary>Copies the node the reader is on and moves on; false when the drawing is refused.</summary>
        private bool Step()
        {
            switch (reader.NodeType)
            {
                case XmlNodeType.Element:
                    return Element();
                case XmlNodeType.EndElement:
                    writer.WriteFullEndElement();
                    break;
                case XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.SignificantWhitespace:
                    writer.WriteString(reader.Value);
                    break;
                case XmlNodeType.EntityReference:
                    return false;
            }

            reader.Read();
            return true;
        }

        private bool Element()
        {
            if (++_elements > MaxElements || reader.Depth > MaxDepth)
                return false;
            var name = reader.LocalName;
            if (name == "use" && ++_uses > MaxUses)
                return false;
            if (Refused.Contains(name) || !SvgReferences.IsAllowedPicture(reader))
            {
                reader.Skip();
                return true;
            }

            if (name == "style")
                return Style();
            var root = _size is null;
            writer.WriteStartElement(reader.Prefix, name, reader.NamespaceURI);
            if (root)
                _size = SvgRoot.Write(reader, writer);
            else
                CopyAttributes();
            reader.MoveToElement();
            if (root)
                SvgRoot.WriteBackground(reader, writer);
            if (reader.IsEmptyElement)
                writer.WriteEndElement();
            reader.Read();
            return true;
        }

        /// <summary>
        /// A style sheet: kept without its <c>@import</c> rules when the rest reaches nothing outside the drawing,
        /// else left out.
        /// </summary>
        private bool Style()
        {
            var prefix = reader.Prefix;
            var ns = reader.NamespaceURI;
            if (SvgReferences.CleanStyleSheet(reader.ReadElementContentAsString()) is { } css)
            {
                writer.WriteStartElement(prefix, "style", ns);
                writer.WriteString(css);
                writer.WriteEndElement();
            }

            return true;
        }

        private void CopyAttributes()
        {
            while (reader.MoveToNextAttribute())
            {
                if (SvgReferences.IsAllowedAttribute(reader))
                    writer.WriteAttributeString(reader.Prefix, reader.LocalName, reader.NamespaceURI, reader.Value);
            }
        }
    }
}
