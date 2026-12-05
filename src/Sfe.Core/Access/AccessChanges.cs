namespace Otools.Net.Sfe.Core.Access;

/// <summary>
/// Counts the changes to accounts, groups, rights and libraries. The caches that read them (rights, sessions, setup
/// state) keep an entry only while the count is the one they read it at, so a change applies to the next request.
/// </summary>
public sealed class AccessChanges
{
    private long _version;

    /// <summary>The count of changes so far.</summary>
    public long Version => Interlocked.Read(ref _version);

    /// <summary>
    /// Raised after the settings of a library changed, with its id, so that its options are read again.
    /// </summary>
    public event Action<int>? TenantSettingsChanged;

    /// <summary>
    /// Raised after an account was deleted, with its id, so that the libraries forget what they keep for it (its
    /// favourites: <see cref="Marking.FavouriteCleanup"/>).
    /// </summary>
    public event Action<int>? AccountDeleted;

    /// <summary>Counts a change: the caches read what changed again.</summary>
    public void Changed() => Interlocked.Increment(ref _version);

    /// <summary>Counts a change to the library's settings and raises <see cref="TenantSettingsChanged"/>.</summary>
    public void SettingsChanged(int tenantId)
    {
        Changed();
        TenantSettingsChanged?.Invoke(tenantId);
    }

    /// <summary>Counts a change and raises <see cref="AccountDeleted"/>.</summary>
    public void Deleted(int userId)
    {
        Changed();
        AccountDeleted?.Invoke(userId);
    }
}
