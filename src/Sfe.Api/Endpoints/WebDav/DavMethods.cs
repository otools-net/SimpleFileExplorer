namespace Otools.Net.Sfe.Api.Endpoints.WebDav;

/// <summary>The methods the network drive answers (RFC 4918, §9), as reads and writes.</summary>
public static class DavMethods
{
    /// <summary>Lists a folder, or reads an item's properties.</summary>
    public const string Propfind = "PROPFIND";

    /// <summary>Sets an item's properties (only its dates, here).</summary>
    public const string Proppatch = "PROPPATCH";

    /// <summary>Makes a folder.</summary>
    public const string Mkcol = "MKCOL";

    /// <summary>Moves or renames an item.</summary>
    public const string Move = "MOVE";

    /// <summary>Copies an item.</summary>
    public const string Copy = "COPY";

    /// <summary>Takes or renews a write lock.</summary>
    public const string Lock = "LOCK";

    /// <summary>Removes a write lock.</summary>
    public const string Unlock = "UNLOCK";

    /// <summary>A method that changes nothing.</summary>
    public static bool IsRead(string method) =>
        HttpMethods.IsGet(method)
        || HttpMethods.IsHead(method)
        || HttpMethods.IsOptions(method)
        || Is(method, Propfind);

    /// <summary>A method that changes the library.</summary>
    public static bool IsWrite(string method) =>
        HttpMethods.IsPut(method)
        || HttpMethods.IsDelete(method)
        || Is(method, Mkcol)
        || Is(method, Move)
        || Is(method, Copy)
        || Is(method, Proppatch)
        || Is(method, Lock)
        || Is(method, Unlock);

    /// <summary><paramref name="method"/> is <paramref name="name"/>, case ignored.</summary>
    public static bool Is(string method, string name) =>
        string.Equals(method, name, StringComparison.OrdinalIgnoreCase);
}
