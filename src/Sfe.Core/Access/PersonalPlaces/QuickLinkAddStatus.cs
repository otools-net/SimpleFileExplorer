namespace Otools.Net.Sfe.Core.Access.PersonalPlaces;

/// <summary>How adding a quick link ended.</summary>
public enum QuickLinkAddStatus
{
    /// <summary>Done: the links were added, or moved when already there.</summary>
    Done,

    /// <summary>
    /// The list would hold more than <see cref="QuickLinkService.MaxLinks"/> links: nothing was changed.
    /// </summary>
    Full,
}
