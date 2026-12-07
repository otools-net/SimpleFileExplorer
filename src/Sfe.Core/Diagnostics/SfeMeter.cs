using System.Diagnostics.Metrics;

namespace Otools.Net.Sfe.Core.Diagnostics;

/// <summary>
/// SFE's own counters (<see cref="System.Diagnostics.Metrics"/>): the metrics page sums them
/// (agents/docs/features/health-and-metrics.md), and <c>dotnet-counters monitor --counters Sfe</c> shows them too.
/// Counting costs next to nothing while nobody listens.
/// </summary>
public static class SfeMeter
{
    /// <summary>The meter's name.</summary>
    public const string Name = "Sfe";

    private static readonly Meter Meter = new(Name);

    /// <summary>Files that scans wrote to an index (new, changed, or given what they lacked), every space.</summary>
    public static readonly Counter<long> FilesIndexed = Meter.CreateCounter<long>(
        "sfe.scan.files_indexed",
        "{file}",
        "Files written to an index by scans"
    );

    /// <summary>Folders that scans went through, every space.</summary>
    public static readonly Counter<long> DirectoriesScanned = Meter.CreateCounter<long>(
        "sfe.scan.directories_scanned",
        "{folder}",
        "Folders scanned"
    );
}
