namespace Otools.Net.Sfe.Api.Security.RateLimits;

/// <summary>
/// Requests at once per key (a share, or an address's zips), for limits that a rate limiting policy, which counts one
/// key per route, can't add: a share's files whoever asks for them, the zips of an address and of a share. A key holds
/// memory only while requests use it.
/// </summary>
public sealed class ShareGates
{
    private readonly Dictionary<string, Gate> _gates = new(StringComparer.Ordinal);

    private sealed class Gate(int permits)
    {
        public readonly SemaphoreSlim Semaphore = new(permits, permits);
        public int Users;
    }

    /// <summary>
    /// Waits up to <paramref name="wait"/> for one of <paramref name="permits"/> places of <paramref name="key"/>;
    /// null when none freed in time. Disposing the answer frees the place.
    /// </summary>
    public async Task<IDisposable?> EnterAsync(
        string key,
        int permits,
        TimeSpan wait,
        CancellationToken cancellationToken
    )
    {
        Gate gate;
        lock (_gates)
        {
            if (!_gates.TryGetValue(key, out gate!))
                _gates[key] = gate = new Gate(permits);
            gate.Users++;
        }

        var entered = false;
        try
        {
            entered = await gate.Semaphore.WaitAsync(wait, cancellationToken);
        }
        finally
        {
            if (!entered)
                Leave(key, gate, release: false);
        }
        return entered ? new Place(this, key, gate) : null;
    }

    private void Leave(string key, Gate gate, bool release)
    {
        if (release)
            gate.Semaphore.Release();
        lock (_gates)
        {
            if (--gate.Users == 0)
                _gates.Remove(key);
        }
    }

    private sealed class Place(ShareGates gates, string key, Gate gate) : IDisposable
    {
        private int _left;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _left, 1) == 0)
                gates.Leave(key, gate, release: true);
        }
    }
}
