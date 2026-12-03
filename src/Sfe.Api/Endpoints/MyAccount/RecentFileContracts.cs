using Otools.Net.Sfe.Core.Library;

namespace Otools.Net.Sfe.Api.Endpoints.MyAccount;

/// <summary>A file the account opened lately.</summary>
/// <param name="Path">Relative to the library root.</param>
/// <param name="Name">The file's name.</param>
/// <param name="Kind">The kind of file by its extension.</param>
/// <param name="Extension">Its extension, lower case without its dot; null when it has none.</param>
/// <param name="OpenedAt">When the account last opened it (UTC).</param>
/// <param name="Exists">Still there and seen: false once it was moved outside SFE, deleted or hidden.</param>
public sealed record RecentFileView(
    string Path,
    string Name,
    ItemKind Kind,
    string? Extension,
    DateTime OpenedAt,
    bool Exists
);

/// <param name="Path">The file opened, relative to the library root.</param>
public sealed record RecentFileInput(string? Path);
