using System.Collections.Concurrent;

namespace Otools.Net.Sfe.Core.Streaming;

/// <summary>
/// The videos the server converts at the moment, for every library together: one instance for the whole server, as
/// <see cref="Options.Viewing.StreamingOptions.MaxStreams"/> counts them all (like
/// <see cref="Thumbnails.FfmpegLimits"/>).
/// </summary>
public sealed class VideoStreams(TimeProvider time)
{
    private readonly ConcurrentDictionary<Guid, Lease> _streams = new();
    private readonly Lock _gate = new();

    /// <summary>The streams, on the system's clock.</summary>
    public VideoStreams()
        : this(TimeProvider.System) { }

    /// <summary>Running now, oldest first.</summary>
    public IReadOnlyList<StreamActivity> List() =>
        [.. _streams.Values.Select(s => s.Snapshot()).OrderBy(s => s.Started)];

    /// <summary>
    /// Registers a stream, unless <paramref name="max"/> are running. A stream of the same client (one player, which
    /// seeks by asking again from another position) is stopped first and doesn't count: the viewer's browser drops the
    /// old request, but not always before sending the new one.
    /// </summary>
    /// <returns>Null when the server is busy; else the stream, to dispose of when it ends.</returns>
    public Lease? TryBegin(StreamStart stream, int max)
    {
        lock (_gate)
        {
            if (stream.Client is { } client)
            {
                foreach (var previous in _streams.Values.Where(s => s.Client == client))
                    previous.Stop();
            }

            if (_streams.Values.Count(s => !s.Stopped) >= Math.Max(1, max))
                return null;
            var lease = new Lease(this, stream, time.GetUtcNow());
            _streams[lease.Id] = lease;
            return lease;
        }
    }

    /// <summary>One stream: counts what is sent, stops when asked, leaves the list once disposed of.</summary>
    public sealed class Lease : IDisposable
    {
        private readonly VideoStreams _owner;
        private readonly CancellationTokenSource _stop = new();
        private readonly StreamActivity _activity;
        private long _bytes;

        internal Lease(VideoStreams owner, StreamStart stream, DateTimeOffset started)
        {
            _owner = owner;
            Client = stream.Client;
            _activity = new StreamActivity(
                Guid.NewGuid(),
                stream.Path,
                stream.Viewer,
                stream.Start,
                stream.Transcoded,
                started,
                0
            );
        }

        /// <summary>The stream's id.</summary>
        public Guid Id => _activity.Id;

        internal string? Client { get; }

        /// <summary>Cancelled when a newer stream of the same player replaced this one.</summary>
        public CancellationToken Stopping => _stop.Token;

        internal bool Stopped => _stop.IsCancellationRequested;

        /// <summary>Counts <paramref name="bytes"/> sent to the viewer.</summary>
        public void Sent(int bytes) => Interlocked.Add(ref _bytes, bytes);

        internal StreamActivity Snapshot() => _activity with { Bytes = Interlocked.Read(ref _bytes) };

        internal void Stop()
        {
            try
            {
                _stop.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // Ended in the meantime.
            }
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            _owner._streams.TryRemove(Id, out _);
            _stop.Dispose();
        }
    }
}
