namespace Otools.Net.Sfe.Api.Monitoring;

/// <summary>
/// <c>--health [address]</c>: asks the SFE running on this computer (or in this container) whether it is ready
/// (<see cref="HealthEndpoints.Ready"/>), prints the answer and stops: 0 when ready, 1 otherwise. The Docker image's
/// <c>HEALTHCHECK</c> runs it, as the image has neither curl nor wget. Without an address it takes the first one SFE
/// listens on from the environment (<c>Urls</c>, <c>ASPNETCORE_URLS</c>, <c>DOTNET_URLS</c>), else the shipped
/// <c>http://localhost:5080</c>; a wildcard host (<c>+</c>, <c>*</c>, <c>0.0.0.0</c>, <c>[::]</c>) is asked as
/// <c>localhost</c>.
/// </summary>
public static partial class HealthProbe
{
    /// <summary>The switch.</summary>
    public const string Argument = "--health";

    /// <summary>Where SFE listens when nothing says otherwise (the shipped appsettings.json).</summary>
    private const string DefaultAddress = "http://localhost:5080";

    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);

    private static readonly string[] UrlVariables = ["URLS", "ASPNETCORE_URLS", "DOTNET_URLS"];

    /// <summary>The exit code when the arguments hold <see cref="Argument"/>; null otherwise.</summary>
    public static int? TryRun(string[] args)
    {
        var at = Array.FindIndex(args, a => string.Equals(a, Argument, StringComparison.OrdinalIgnoreCase));
        if (at < 0)
            return null;
        var given = at + 1 < args.Length && !args[at + 1].StartsWith('-') ? args[at + 1] : null;
        var listening = given ?? FromEnvironment();
        if (ProbeAddress(listening) is not { } address)
        {
            Console.Error.WriteLine($"SFE: {listening} is not an http or https address.");
            return 2;
        }

        return Probe(address);
    }

    /// <summary>
    /// The readiness address under <paramref name="listening"/> (a listening address, or the server's base address);
    /// null when it isn't an http(s) address.
    /// </summary>
    public static Uri? ProbeAddress(string listening)
    {
        var addresses = listening.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var chosen = addresses.FirstOrDefault(a => a.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            ?? addresses.FirstOrDefault();
        if (chosen is null)
            return null;
        var withHost = WildcardHost().Replace(chosen, "${scheme}localhost", 1);
        if (!Uri.TryCreate(withHost, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            return null;
        return new Uri(uri.GetLeftPart(UriPartial.Path).TrimEnd('/') + HealthEndpoints.Ready);
    }

    private static string FromEnvironment()
    {
        var variables = Environment.GetEnvironmentVariables();
        foreach (var name in UrlVariables)
        {
            var value = variables
                .Keys.OfType<string>()
                .Where(key => string.Equals(key, name, StringComparison.OrdinalIgnoreCase))
                .Select(key => variables[key] as string)
                .FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
            if (value is not null)
                return value;
        }

        return DefaultAddress;
    }

    private static int Probe(Uri address)
    {
        // Its own server on this computer: a certificate made for the public name is not checked.
        using var handler = new HttpClientHandler();
        if (address.IsLoopback)
        {
            handler.ServerCertificateCustomValidationCallback =
                HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
        }

        using var client = new HttpClient(handler) { Timeout = Wait };
        try
        {
            using var response = client.GetAsync(address).GetAwaiter().GetResult();
            var body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            Console.Out.WriteLine($"SFE at {address}: {(int)response.StatusCode} {body}");
            return response.IsSuccessStatusCode ? 0 : 1;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            Console.Out.WriteLine($"SFE at {address} does not answer: {ex.Message}");
            return 1;
        }
    }

    [System.Text.RegularExpressions.GeneratedRegex(
        @"^(?<scheme>https?://)(\+|\*|0\.0\.0\.0|\[::\])(?=[:/]|$)",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase
    )]
    private static partial System.Text.RegularExpressions.Regex WildcardHost();
}
