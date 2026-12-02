namespace Otools.Net.Sfe.Core.Mail;

/// <summary>
/// The address people open SFE at (<see cref="Options.SfeOptions.PublicAddress"/>), and the links made on it for
/// messages.
/// </summary>
public static class PublicAddresses
{
    /// <summary>The longest address taken.</summary>
    public const int MaxLength = 2048;

    /// <summary>An absolute http or https address without user, query or fragment.</summary>
    public static bool IsAddress(string? address) =>
        address is { Length: <= MaxLength }
        && Uri.TryCreate(address.Trim(), UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
        && string.IsNullOrEmpty(uri.UserInfo)
        && string.IsNullOrEmpty(uri.Query)
        && string.IsNullOrEmpty(uri.Fragment);

    /// <summary>
    /// The address of the client's <paramref name="page"/> under <paramref name="address"/>, with
    /// <paramref name="fragment"/> after <c>#</c> (never sent to the server nor kept in proxy logs); null without a
    /// valid address.
    /// </summary>
    public static string? Link(string? address, string page, string fragment) =>
        IsAddress(address) ? $"{address!.Trim().TrimEnd('/')}/{page}#{fragment}" : null;
}
