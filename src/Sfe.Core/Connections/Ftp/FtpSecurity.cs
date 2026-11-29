namespace Otools.Net.Sfe.Core.Connections.Ftp;

/// <summary>How an FTP connection protects what it sends.</summary>
public enum FtpSecurity
{
    /// <summary>TLS asked for after connecting (<c>AUTH TLS</c>, explicit FTPS): the default.</summary>
    Explicit,

    /// <summary>TLS from the first byte (implicit FTPS, <c>ftps://</c>, port 990).</summary>
    Implicit,

    /// <summary>Plain FTP: the password and files sent as they are, only when the person ticked it.</summary>
    Plain,
}
