using System.Net;
using Otools.Net.Sfe.Api.Maintenance;
using Otools.Net.Sfe.Api.Security.InstallChecks;

namespace Otools.Net.Sfe.Api.LocalName;

/// <summary>
/// Decides at start whether the name is announced: the setting on, a valid name, not in a container, an External
/// server (a Local one refuses other devices), and listening on a private address of this computer, whose cards are
/// the only ones answered on (never a public address).
/// </summary>
public static class LocalNameGate
{
    /// <summary>What to announce, or why nothing.</summary>
    /// <param name="configuration">The server's configuration.</param>
    /// <param name="bound">The addresses SFE listens on (Kestrel's).</param>
    /// <param name="cards">This computer's cards with a private address (<see cref="MdnsInterfaces.OfThisComputer"/>).
    /// </param>
    /// <param name="inContainer">SFE runs in a container.</param>
    public static LocalNamePlan Decide(
        IConfiguration configuration,
        IEnumerable<string> bound,
        IReadOnlyList<MdnsInterface> cards,
        bool inContainer
    )
    {
        var name = LocalNameSettings.Name(configuration);
        var refusal = Refusal(configuration, name, inContainer);
        if (refusal is { } state)
            return new LocalNamePlan(state, null);

        return Listening(bound, cards) is { } listening
            ? new LocalNamePlan(LocalNameState.Starting, listening with { Name = name })
            : new LocalNamePlan(LocalNameState.NoLocalNetwork, null);
    }

    /// <summary>Why the name isn't announced, in a sentence for the log.</summary>
    public static string Explain(LocalNameState state) =>
        state switch
        {
            LocalNameState.InvalidName =>
                $"{LocalNameSettings.NameKey} must be letters, digits and hyphens (63 at most)",
            LocalNameState.Container => "SFE runs in a container, whose network rarely lets multicast through",
            LocalNameState.LocalMode => "SFE is in Local mode, so other devices can't open it",
            LocalNameState.NoLocalNetwork => "SFE doesn't listen on an address of the local network (Urls)",
            LocalNameState.Conflict => "another device already answers for this name",
            _ => state.ToString(),
        };

    private static LocalNameState? Refusal(IConfiguration configuration, string name, bool inContainer)
    {
        if (!LocalNameSettings.IsEnabled(configuration))
            return LocalNameState.Off;
        if (!LocalNameSettings.IsValidName(name))
            return LocalNameState.InvalidName;
        if (inContainer)
            return LocalNameState.Container;
        if (ServerModes.IsLocal(configuration))
            return LocalNameState.LocalMode;
        return null;
    }

    /// <summary>
    /// The first http(s) binding on a private address of this computer, with the cards it covers: all of them for a
    /// wildcard (<c>http://*:5080</c>), the one holding the address for an IP; a host name or loopback, none.
    /// </summary>
    private static MdnsHost? Listening(IEnumerable<string> bound, IReadOnlyList<MdnsInterface> cards)
    {
        foreach (var address in bound)
        {
            if (LocalNetworkAddresses.Parse(address) is not { } binding)
                continue;
            List<MdnsInterface> covered = LocalNetworkAddresses.IsWildcard(binding.Host)
                ? [.. cards]
                : [.. cards.Where(card => Matches(card, binding.Host))];
            if (covered.Count > 0)
                return new MdnsHost(LocalNameSettings.DefaultName, binding.Scheme, binding.Port, covered);
        }

        return null;
    }

    private static bool Matches(MdnsInterface card, string host) =>
        IPAddress.TryParse(host.Trim('[', ']'), out var ip) && ip.Equals(card.Address);
}
