namespace Otools.Net.Sfe.Api.Endpoints.ChangeFeed;

/// <summary>
/// The change feeds one caller may keep open at once: <see cref="ChangeEndpoints.MaxStreamsPerCaller"/>, raised only
/// for the end-to-end tests, whose parallel browsers all sign in as one administrator
/// (agents/docs/features/change-feed.md).
/// </summary>
/// <remarks>
/// The raise is no setting: it is the environment variable <see cref="TestVariable"/>, taken only when the host runs
/// in the Development environment, so no settings file and no production install can lower the protection by
/// mistake. It is logged as a warning when taken.
/// </remarks>
internal sealed class ChangeFeedLimit
{
    /// <summary>The environment variable of the end-to-end tests' server that raises the limit.</summary>
    public const string TestVariable = "SFE_E2E_CHANGE_FEEDS_PER_CALLER";

    /// <summary>The limit of the server's environment.</summary>
    public ChangeFeedLimit(IHostEnvironment environment, ILogger<ChangeFeedLimit> log)
        : this(environment.IsDevelopment(), Environment.GetEnvironmentVariable(TestVariable), log) { }

    /// <summary>The limit for a host in Development or not, with the test variable's value (null: unset).</summary>
    internal ChangeFeedLimit(bool development, string? raise, ILogger log)
    {
        if (!int.TryParse(raise, out var raised) || raised <= ChangeEndpoints.MaxStreamsPerCaller)
            return;
        if (!development)
        {
            log.LogWarning("{Variable} is ignored: the server doesn't run in Development.", TestVariable);
            return;
        }
        PerCaller = raised;
        log.LogWarning("Change feeds per caller raised to {Limit} for tests ({Variable}).", raised, TestVariable);
    }

    /// <summary>The feeds one caller may keep open at once.</summary>
    public int PerCaller { get; } = ChangeEndpoints.MaxStreamsPerCaller;
}
