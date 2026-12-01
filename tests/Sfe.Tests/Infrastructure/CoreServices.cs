using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Options;

namespace Otools.Net.Sfe.Tests.Infrastructure;

/// <summary>Core services wired against a <see cref="TestLibrary"/> and its SQLite index.</summary>
public sealed class CoreServices : IAsyncDisposable
{
    private readonly ServiceProvider _provider;

    private CoreServices(ServiceProvider provider) => _provider = provider;

    public static async Task<CoreServices> CreateAsync(
        TestLibrary library,
        Action<IDictionary<string, string?>>? configure = null,
        Action<ILoggingBuilder>? logging = null
    )
    {
        var settings = library.Settings();
        configure?.Invoke(settings);

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var collection = new ServiceCollection()
            .AddLogging(builder => logging?.Invoke(builder))
            .AddSfeCore(configuration);
        AddAccountServices(collection, configuration);
        var services = collection.BuildServiceProvider(validateScopes: true);

        await services.GetRequiredService<DatabaseInitializer>().InitializeAsync();
        return new CoreServices(services);
    }

    /// <summary>
    /// The services of the accounts' database the application hands each library (TenantHost.AddServerServices): the
    /// file classes take them, and use them only when the container is bound to a library, which these never are.
    /// </summary>
    private static void AddAccountServices(IServiceCollection services, IConfiguration configuration)
    {
        var provider = configuration.GetSection("Sfe:Database").Get<DatabaseOptions>()?.Provider
            ?? DatabaseProvider.SqlServer;
        var connectionString = ServiceCollectionExtensions.ConnectionStringOf(configuration, provider, null);
        services.AddDbContextFactory<AccessDbContext>(options =>
            SfeDatabase.Configure(options, provider, connectionString, AccessDbContext.MigrationsHistoryTable)
        );
        services.AddSingleton<AccessChanges>();
        services.AddSingleton<FolderRuleService>();
        services.AddSingleton<QuickLinkService>();
        services.AddSingleton<HomeFolderService>();
        services.AddSingleton<RecentFileService>();
    }

    public T Get<T>()
        where T : notnull => _provider.GetRequiredService<T>();

    public ValueTask DisposeAsync() => _provider.DisposeAsync();
}
