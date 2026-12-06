using MetadataExtractor;
using MetadataExtractor.Formats.Iptc;
using MetadataDirectory = MetadataExtractor.Directory;

namespace Otools.Net.Sfe.Core.Indexing.PhotoMetadata;

/// <summary>
/// The IPTC-IIM block (record 2, as the IPTC Photo Metadata standard maps it): object name as the title, keywords and
/// the date and time created.
/// </summary>
internal static class IptcTags
{
    public static void Add(IReadOnlyList<MetadataDirectory> directories, PhotoDetailsBuilder details)
    {
        foreach (var iptc in directories.OfType<IptcDirectory>())
        {
            details.AddTaken(
                TakenTime.FromIptc(
                    iptc.GetString(IptcDirectory.TagDateCreated),
                    iptc.GetString(IptcDirectory.TagTimeCreated)
                )
            );
            details.AddTitle(iptc.GetString(IptcDirectory.TagObjectName));
            details.AddKeywords(iptc.GetStringArray(IptcDirectory.TagKeywords) ?? []);
        }
    }
}
