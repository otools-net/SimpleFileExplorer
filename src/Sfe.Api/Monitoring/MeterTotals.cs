using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Otools.Net.Sfe.Core.Diagnostics;

namespace Otools.Net.Sfe.Api.Monitoring;

/// <summary>
/// The totals of SFE's own counters (<see cref="SfeMeter"/>) since this server started listening, by instrument
/// name. The counters are static: in a process holding several servers (the tests), each one's totals hold them all.
/// </summary>
public sealed class MeterTotals : IDisposable
{
    private readonly ConcurrentDictionary<string, long> _totals = new(StringComparer.Ordinal);
    private readonly MeterListener _listener = new();

    /// <summary>Starts listening to <see cref="SfeMeter"/>.</summary>
    public MeterTotals()
    {
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Name == SfeMeter.Name)
                listener.EnableMeasurementEvents(instrument);
        };
        _listener.SetMeasurementEventCallback<long>(
            (instrument, value, _, _) => _totals.AddOrUpdate(instrument.Name, value, (_, total) => total + value)
        );
        _listener.Start();
    }

    /// <summary>The total of the counter named <paramref name="instrument"/>; 0 before its first count.</summary>
    public long Of(string instrument) => _totals.GetValueOrDefault(instrument);

    /// <inheritdoc/>
    public void Dispose() => _listener.Dispose();
}
