using System.Text.Json.Serialization;

namespace Otools.Net.Sfe.Core.Options.Server;

/// <summary>Which folders are kept awake (<see cref="KeepAliveOptions.Mode"/>).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<KeepAliveMode>))]
public enum KeepAliveMode
{
    /// <summary>No folder is kept awake.</summary>
    Off,

    /// <summary>
    /// Only folders on a network share (a UNC path, a mapped drive, a CIFS/NFS/SSHFS mount), links followed.
    /// </summary>
    Auto,

    /// <summary>Every folder, also one SFE can't tell is on the network.</summary>
    Always,
}
