using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Options;
using Otools.Net.Sfe.Core.Paths;
using Otools.Net.Sfe.Core.Tasks;

namespace Otools.Net.Sfe.Core.FileTracking;

/// <summary>What every <see cref="SimilarComparison"/> works with, given together.</summary>
/// <param name="DbFactory">The index.</param>
/// <param name="Paths">The library's root.</param>
/// <param name="Duplicates">Turns index rows into the items listed.</param>
/// <param name="Options">The settings, read at each comparison and page.</param>
/// <param name="History">The run history each comparison is written to.</param>
public sealed record SimilarComparisonServices(
    IDbContextFactory<SfeDbContext> DbFactory,
    LibraryPaths Paths,
    DuplicateFinder Duplicates,
    IOptionsMonitor<SfeOptions> Options,
    TaskHistory History
);
