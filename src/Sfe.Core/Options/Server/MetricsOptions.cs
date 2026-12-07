namespace Otools.Net.Sfe.Core.Options.Server;

/// <summary>
/// The metrics page for Prometheus (<c>Sfe:Metrics</c>, <c>/metrics</c>, agents/docs/features/health-and-metrics.md).
/// Only in the configuration: whoever runs the server decides who may read how it is used.
/// </summary>
public sealed class MetricsOptions
{
    /// <summary>The shortest <see cref="Token"/> accepted.</summary>
    public const int MinimumTokenLength = 16;

    /// <summary>
    /// <c>/metrics</c> answers (off by default: the address then answers as missing). Read at each request.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// The secret a scraper sends as <c>Authorization: Bearer</c>, at least <see cref="MinimumTokenLength"/>
    /// characters; then anyone sending it may read the page. None: only this computer may (a scraper on the server
    /// itself, reaching it as <c>localhost</c>). A shorter one keeps the page closed to everyone.
    /// </summary>
    public string? Token { get; set; }
}
