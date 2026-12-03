using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core.Options.Server;

namespace Otools.Net.Sfe.Core.KeepAlive;

/// <summary>Each folder kept awake: its state, and what a ping's outcome changes in it (and logs).</summary>
public sealed partial class KeepAliveService
{
    private void Succeeded(Folder folder, KeepAliveMethod method, TimeSpan duration)
    {
        if (folder.FailingSince is { } since)
        {
            _logger.LogInformation("Keep alive: {Folder} answers again (failing since {Since:u})", folder.Path, since);
        }
        else if (folder.LastPing is null)
        {
            _logger.LogInformation(
                "Keep alive: pinging {Folder} every {Interval} s",
                folder.Path,
                Settings.IntervalSeconds
            );
        }

        folder.Record(method, duration, null);
    }

    private void Failed(Folder folder, KeepAliveMethod method, string error)
    {
        if (folder.FailingSince is null)
            _logger.LogWarning("Keep alive: {Folder} does not answer: {Error}", folder.Path, error);
        folder.Record(method, null, error);
    }

    private void Skipped(Folder folder)
    {
        if (!folder.ToldNotNetwork)
        {
            _logger.LogInformation(
                "Keep alive: {Folder} is not on the network, not pinged (mode Always pings it anyway)",
                folder.Path
            );
        }

        folder.ToldNotNetwork = true;
    }

    private sealed class Folder(string path, bool isRoot)
    {
        private readonly Lock _gate = new();
        private DateTimeOffset? _lastPing;
        private TimeSpan? _duration;
        private string? _error;
        private DateTimeOffset? _failingSince;
        private KeepAliveMethod? _method;

        public string Path { get; } = path;
        public bool IsRoot { get; } = isRoot;
        public volatile Task<bool>? Running;
        public bool? IsNetwork;
        public bool ToldNotNetwork;

        public DateTimeOffset? LastPing
        {
            get
            {
                lock (_gate)
                    return _lastPing;
            }
        }
        public DateTimeOffset? FailingSince
        {
            get
            {
                lock (_gate)
                    return _failingSince;
            }
        }

        public void Record(KeepAliveMethod method, TimeSpan? duration, string? error)
        {
            lock (_gate)
            {
                _lastPing = DateTimeOffset.UtcNow;
                _method = method;
                _duration = duration;
                _error = error;
                _failingSince = error is null ? null : _failingSince ?? _lastPing;
            }
        }

        public KeepAliveFolder ToView()
        {
            lock (_gate)
            {
                return new KeepAliveFolder(
                    Path,
                    IsRoot,
                    IsNetwork,
                    _lastPing,
                    _duration,
                    _error,
                    _failingSince,
                    Running is { IsCompleted: false },
                    _method
                );
            }
        }
    }
}
