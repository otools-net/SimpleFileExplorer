using Otools.Net.Sfe.Core.Access.PersonalPlaces;

namespace Otools.Net.Sfe.Tests.Accounts;

/// <summary>
/// Records made at once for one account (two devices, or the web client's parallel requests), shared by the tests
/// of each database provider.
/// </summary>
internal static class RecentFileRaces
{
    private const int Rounds = 4;
    private const int RecordsPerRound = 32;

    /// <summary>
    /// Fills the list to the cap, then records files at once, round after round: new ones (the oldest are trimmed),
    /// ones already listed (moved to the top) and the same new one twice. Every record succeeds; a last one leaves
    /// exactly <see cref="RecentFileService.MaxFiles"/> files, each once, the last opened first.
    /// </summary>
    public static async Task RecordAtOnceAsync(
        RecentFileService service,
        int userId,
        int tenantId,
        CancellationToken cancellationToken
    )
    {
        for (var i = 0; i < RecentFileService.MaxFiles; i++)
            await service.RecordAsync(userId, tenantId, $"Old {i}.txt", cancellationToken);

        for (var round = 0; round < Rounds; round++)
        {
            var at = round;
            await Task.WhenAll(
                Enumerable
                    .Range(0, RecordsPerRound)
                    .Select(i =>
                        Task.Run(
                            () => service.RecordAsync(userId, tenantId, PathOf(at, i), cancellationToken),
                            cancellationToken
                        )
                    )
            );
        }

        await service.RecordAsync(userId, tenantId, "Last.txt", cancellationToken);
        var paths = (await service.GetAsync(userId, tenantId, cancellationToken)).Select(f => f.Path).ToList();

        Assert.HasCount(RecentFileService.MaxFiles, paths);
        Assert.HasCount(paths.Count, paths.Distinct(StringComparer.OrdinalIgnoreCase));
        Assert.AreEqual("Last.txt", paths[0]);
    }

    /// <summary>A third new (two records of each), a third listed before the round, a third already listed.</summary>
    private static string PathOf(int round, int i) =>
        (i % 3) switch
        {
            0 => $"Round {round} new {i / 6}.txt",
            1 => $"Old {RecentFileService.MaxFiles - 1 - i % 8}.txt",
            _ => $"Round {Math.Max(0, round - 1)} new {i % 4}.txt",
        };
}
