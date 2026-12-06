namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>How taking a WebDAV lock ended.</summary>
public enum DavLockTaking
{
    /// <summary>Taken.</summary>
    Taken,

    /// <summary>Another lock there conflicts with it (RFC 4918: 423).</summary>
    Conflict,

    /// <summary>The account holds as many locks as it may.</summary>
    AccountFull,

    /// <summary>The space holds as many locks as it may.</summary>
    SpaceFull,
}
