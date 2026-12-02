namespace Otools.Net.Sfe.Api.Endpoints.Administration;

/// <summary>A library, as the server administration shows it.</summary>
/// <param name="Id">The library's id.</param>
/// <param name="Slug">Its short name, in addresses.</param>
/// <param name="Name">Its name, shown.</param>
/// <param name="GuestAccess">Visitors without an account may browse it, with the rights of its Guests group.</param>
/// <param name="IsDefault">The library of the configuration, created on the first start: it cannot be deleted.</param>
/// <param name="Disabled">Turned off: nobody can open it, its folders and index are kept.</param>
/// <param name="Root">Full path of the space's library folder on the server.</param>
/// <param name="DisabledRights">The rights nobody gets in it.</param>
/// <param name="Members">Accounts with a group in the space.</param>
/// <param name="Groups">Groups of the space, the built-in ones included.</param>
public sealed record TenantDetails(
    int Id,
    string Slug,
    string Name,
    bool GuestAccess,
    bool IsDefault,
    bool Disabled,
    string Root,
    IReadOnlyList<string> DisabledRights,
    int Members,
    int Groups
);

/// <summary>A folder to pick as a library's folder.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Path">Its full path on the server.</param>
public sealed record FolderChoice(string Name, string Path);

/// <summary>The folders to pick a library's folder from.</summary>
/// <param name="Path">The folder listed; null for the list of allowed roots.</param>
/// <param name="Parent">The folder above, while it is still inside an allowed root; null at a root.</param>
/// <param name="Folders">The folders inside <paramref name="Path"/>, or the allowed roots.</param>
public sealed record FolderPicker(string? Path, string? Parent, IReadOnlyList<FolderChoice> Folders);
