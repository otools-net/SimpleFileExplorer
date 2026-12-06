namespace Otools.Net.Sfe.Api.Endpoints.Sharing;

/// <summary>What a guest's request does with a share, checked by <see cref="SharedGate"/>.</summary>
internal enum SharedUse
{
    /// <summary>Lists or reads its files: never a drop link's.</summary>
    Read,

    /// <summary>Reads its summary (title, options): any link.</summary>
    Summary,

    /// <summary>Sends a file: a drop link only.</summary>
    Drop,
}
