using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Otools.Net.Sfe.Core;
using Otools.Net.Sfe.Core.Access;
using Otools.Net.Sfe.Core.Access.FolderPolicies;
using Otools.Net.Sfe.Core.Access.PersonalPlaces;
using Otools.Net.Sfe.Core.Connections;
using Otools.Net.Sfe.Core.Connections.Indexing;
using Otools.Net.Sfe.Core.Connections.ItemChanges;
using Otools.Net.Sfe.Core.Connections.Listings;
using Otools.Net.Sfe.Core.Data;
using Otools.Net.Sfe.Core.Options.Server;
using Otools.Net.Sfe.Core.Settings.Levels;
using Otools.Net.Sfe.Core.Transfers;
using Otools.Net.Sfe.Tests.Infrastructure.Connections;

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
        await AddFirstLibraryAsync(services);
        return new CoreServices(services);
    }

    /// <summary>
    /// The accounts' tables and the first library's row, as a finished setup leaves them: its settings are saved
    /// at the library's level.
    /// </summary>
    private static async Task AddFirstLibraryAsync(IServiceProvider services)
    {
        await services.GetRequiredService<AccessDatabaseInitializer>().InitializeAsync();
        await using var db = await services
            .GetRequiredService<Microsoft.EntityFrameworkCore.IDbContextFactory<AccessDbContext>>()
            .CreateDbContextAsync();
        if (db.Tenants.Any(t => t.IsDefault))
            return;
        var tenant = NewTenants.Create("Library", AccessService.DefaultTenantSlug);
        tenant.IsDefault = true;
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync();
        services.GetRequiredService<AccessChanges>().Changed();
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
        services.AddSingleton<AccessDatabaseInitializer>();
        services.AddSingleton<FolderRuleService>();
        services.AddSingleton<QuickLinkService>();
        services.AddSingleton<HomeFolderService>();
        services.AddSingleton<FolderOrderService>();
        services.AddSingleton<RecentFileService>();
        services.AddSingleton<Otools.Net.Sfe.Core.Access.Sharing.PublicShareTargets>();
        // Settings by level and the index of connections, as AddSfeAccess registers them (no connection is added).
        services.AddSingleton(configuration);
        services.AddSingleton<SettingRows>();
        services.AddSingleton<SettingLayers>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<ICredentialProtector, FakeProtector>();
        services.AddSingleton<ConnectionProviders>();
        services.AddSingleton<ConnectionService>();
        services.AddSingleton<ConnectionGates>();
        services.AddSingleton<TransferCalls>();
        services.AddSingleton<ConnectionChanges>();
        services.AddSingleton<RemoteListings>();
        services.AddSingleton<ConnectionIndexSources>();
    }

    public T Get<T>()
        where T : notnull => _provider.GetRequiredService<T>();

    public ValueTask DisposeAsync() => _provider.DisposeAsync();
}
