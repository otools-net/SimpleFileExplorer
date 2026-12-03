namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// The folder of a library an account chose as its home there (the sidebar's Home), over the default of its groups
/// (<see cref="UserGroup.HomeFolder"/>). Kept by path: a folder that went away stays chosen, shown as missing.
/// </summary>
public sealed class HomeFolder
{
    /// <summary>The account that chose it.</summary>
    public int UserId { get; set; }

    /// <summary>The library the folder is in.</summary>
    public int TenantId { get; set; }

    /// <summary>Relative to the library root, '/' separated; empty for the root itself.</summary>
    public string Path { get; set; } = string.Empty;
}
