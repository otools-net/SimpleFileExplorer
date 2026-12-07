using System.Diagnostics;
using Otools.Net.Sfe.Api.Tenancy;
using Otools.Net.Sfe.Core.Connections.Previews;
using Otools.Net.Sfe.Core.Diagnostics;
using Otools.Net.Sfe.Core.Logs;

namespace Otools.Net.Sfe.Api.Monitoring;

/// <summary>
/// The metrics page's text (agents/docs/features/health-and-metrics.md): the version, the requests, the scans' totals,
/// the work waiting in each started space (<see cref="SpaceMetrics"/>), the connections' cache, the log's queue and
/// the process. Everything is read from memory: a scrape never reads the disk nor the database, whatever the size of
/// the libraries.
/// </summary>
public sealed class MetricsReport(
    RequestCounts requests,
    MeterTotals totals,
    TenantRegistry spaces,
    ConnectionCacheStore connectionCache,
    AuditLogProvider log
)
{
    /// <summary>The page, as Prometheus reads it.</summary>
    public string Write()
    {
        var text = new PrometheusText();
        text.Metric("sfe_build_info", "gauge", "The version of SFE that runs")
            .Sample("sfe_build_info", 1, ("version", AppVersion.Version));
        WriteRequests(text);
        WriteScans(text);
        SpaceMetrics.Write(text, spaces.Started);
        WriteServer(text);
        WriteProcess(text);
        return text.ToString();
    }

    private void WriteRequests(PrometheusText text)
    {
        var all = requests.All.ToList();
        text.Metric(
            "sfe_http_requests_total",
            "counter",
            "Requests answered, by part of the server, method and status"
        );
        foreach (var ((area, method, status), tally) in all)
        {
            text.Sample(
                "sfe_http_requests_total",
                tally.Count,
                ("area", area),
                ("method", method),
                ("code", status.ToString(System.Globalization.CultureInfo.InvariantCulture))
            );
        }

        text.Metric("sfe_http_request_duration_seconds", "summary", "Time taken to answer, by part of the server");
        foreach (var area in all.GroupBy(c => c.Key.Area))
        {
            text.Sample("sfe_http_request_duration_seconds_sum", area.Sum(c => c.Value.Seconds), ("area", area.Key));
            text.Sample("sfe_http_request_duration_seconds_count", area.Sum(c => c.Value.Count), ("area", area.Key));
        }
    }

    private void WriteScans(PrometheusText text)
    {
        text.Single(
            "sfe_scan_files_indexed_total",
            "counter",
            "Files that scans wrote to an index (new or changed), every space",
            totals.Of(SfeMeter.FilesIndexed.Name)
        );
        text.Single(
            "sfe_scan_folders_scanned_total",
            "counter",
            "Folders that scans went through, every space",
            totals.Of(SfeMeter.DirectoriesScanned.Name)
        );
    }

    private void WriteServer(PrometheusText text)
    {
        text.Single("sfe_spaces_started", "gauge", "Spaces whose services run", spaces.Started.Count);
        text.Single(
            "sfe_log_entries_waiting",
            "gauge",
            "Log entries waiting to be written to the database",
            log.Queued
        );
        text.Single(
            "sfe_connection_cache_limit_bytes",
            "gauge",
            "The most that the cache of the connections' files may hold",
            (double)connectionCache.Limits.MaxSizeMegabytes * 1024 * 1024
        );
        if (connectionCache.KnownBytes is { } bytes)
        {
            text.Single(
                "sfe_connection_cache_bytes",
                "gauge",
                "What the cache of the connections' files holds (once it was counted)",
                bytes
            );
        }
    }

    private static void WriteProcess(PrometheusText text)
    {
        using var process = Process.GetCurrentProcess();
        text.Single(
            "process_cpu_seconds_total",
            "counter",
            "Processor time used by SFE",
            process.TotalProcessorTime.TotalSeconds
        );
        text.Single("process_resident_memory_bytes", "gauge", "Memory that SFE holds", process.WorkingSet64);
        text.Single(
            "process_start_time_seconds",
            "gauge",
            "When SFE started, in seconds since 1970",
            new DateTimeOffset(process.StartTime.ToUniversalTime()).ToUnixTimeMilliseconds() / 1000.0
        );
        text.Single("dotnet_gc_heap_bytes", "gauge", "Memory of .NET objects", GC.GetTotalMemory(false));
    }
}
