namespace Otools.Net.Sfe.Core.Access.ServerSetup;

/// <summary>The ids of the getting-started checklist's items (the client's `getting-started-items.ts`).</summary>
public static class GettingStartedItems
{
    /// <summary>The space's library folder is there.</summary>
    public const string Library = "library";

    /// <summary>A group made by an administrator.</summary>
    public const string Groups = "groups";

    /// <summary>A folder rule.</summary>
    public const string Folders = "folders";

    /// <summary>Another account in the space.</summary>
    public const string Accounts = "accounts";

    /// <summary>A connection the space can see.</summary>
    public const string Connection = "connection";

    /// <summary>
    /// An External server's exposure check finds nothing to fix (Sfe.Api's <c>ExposureCheck</c>: added by the route,
    /// as Core doesn't know it).
    /// </summary>
    public const string Exposure = "exposure";
}
