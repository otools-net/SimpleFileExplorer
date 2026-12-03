using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Otools.Net.Sfe.Core.Data;

/// <summary>
/// Every date in <c>timestamp without time zone</c>, written with its kind set to <c>Unspecified</c>: SFE writes UTC
/// (most columns) and local times (file dates), and Npgsql refuses <c>Utc</c> in a <c>timestamp</c> column. Values
/// read back <c>Unspecified</c>, as SQL Server and SQLite give them.
/// </summary>
internal static class PostgresDates
{
    public const string ColumnType = "timestamp without time zone";

    private static readonly ValueConverter<DateTime, DateTime> Unspecified = new(
        value => DateTime.SpecifyKind(value, DateTimeKind.Unspecified),
        value => value
    );

    public static void Configure(ModelBuilder modelBuilder)
    {
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
            {
                if ((Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType) != typeof(DateTime))
                    continue;
                property.SetValueConverter(Unspecified);
                property.SetColumnType(ColumnType);
            }
        }
    }
}
