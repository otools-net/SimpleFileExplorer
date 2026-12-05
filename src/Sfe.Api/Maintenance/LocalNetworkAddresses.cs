using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Otools.Net.Sfe.Api.Maintenance;

/// <summary>
/// The addresses a phone on the local network can open SFE at, from what the server listens on (Kestrel's addresses,
/// e.g. <c>http://[::]:5000</c>) and this computer's addresses on private networks (10/8, 172.16/12, 192.168/16).
/// For the QR code of the administration overview.
/// </summary>
public static class LocalNetworkAddresses
{
    /// <summary>
    /// The origins (<c>http://192.168.1.20:5000</c>) a phone may open, and whether the server listens on this
    /// computer only (<c>localhost</c>, 127.0.0.1, [::1]; not when no address is known).
    /// </summary>
    /// <param name="bound">The addresses the server listens on.</param>
    /// <param name="local">This computer's addresses on the local network (<see cref="OfThisComputer"/>).</param>
    public static (IReadOnlyList<string> Origins, bool ThisComputerOnly) Describe(
        IEnumerable<string> bound,
        IReadOnlyList<IPAddress> local
    )
    {
        var origins = new List<string>();
        var (loopback, other) = (false, false);
        foreach (var address in bound)
        {
            if (Parse(address) is not { } binding)
                continue;
            if (IsLoopback(binding.Host))
            {
                loopback = true;
                continue;
            }

            other = true;
            IEnumerable<string> hosts = IsWildcard(binding.Host)
                ? local.Select(ip => ip.AddressFamily == AddressFamily.InterNetworkV6 ? $"[{ip}]" : ip.ToString())
                : [binding.Host];
            origins.AddRange(hosts.Select(host => $"{binding.Scheme}://{host}:{binding.Port}"));
        }

        return ([.. origins.Distinct(StringComparer.OrdinalIgnoreCase)], loopback && !other);
    }

    /// <summary>
    /// This computer's IPv4 addresses on private networks, from the network interfaces that are up; none in a
    /// container (its addresses are the container's, which phones can't reach).
    /// </summary>
    public static IReadOnlyList<IPAddress> OfThisComputer()
    {
        if (Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER") == "true")
            return [];
        try
        {
            return
            [
                .. NetworkInterface
                    .GetAllNetworkInterfaces()
                    .Where(nic =>
                        nic.OperationalStatus == OperationalStatus.Up
                        && nic.NetworkInterfaceType != NetworkInterfaceType.Loopback
                    )
                    .SelectMany(nic => nic.GetIPProperties().UnicastAddresses)
                    .Select(unicast => unicast.Address)
                    .Where(IsPrivate)
                    .Distinct(),
            ];
        }
        catch (NetworkInformationException)
        {
            return [];
        }
    }

    /// <summary>An IPv4 address of a private network (RFC 1918): what home routers give.</summary>
    internal static bool IsPrivate(IPAddress address)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork)
            return false;
        var bytes = address.GetAddressBytes();
        return bytes[0] == 10
            || (bytes[0] == 172 && bytes[1] is >= 16 and <= 31)
            || (bytes[0] == 192 && bytes[1] == 168);
    }

    internal static BindingAddress? Parse(string address)
    {
        try
        {
            var binding = BindingAddress.Parse(address);
            return binding.IsUnixPipe || binding.Scheme is not ("http" or "https") ? null : binding;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    internal static bool IsWildcard(string host) => host is "*" or "+" or "0.0.0.0" or "[::]" or "::";

    private static bool IsLoopback(string host) =>
        host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
        || (IPAddress.TryParse(host.Trim('[', ']'), out var ip) && IPAddress.IsLoopback(ip));
}
