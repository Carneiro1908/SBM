using System.Text.Json;
using System.Reflection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SBM.AuthApi.Data;
using SBM.BprApi.Data;

namespace SBM.ServiceTests;

internal static class NullService
{
    public static T Create<T>() where T : class
        => DispatchProxy.Create<T, NullServiceProxy>();

    private class NullServiceProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
            => targetMethod?.ReturnType.IsValueType == true
                ? Activator.CreateInstance(targetMethod.ReturnType)
                : null;
    }
}

internal sealed class AuthTestDatabase : IAsyncDisposable
{
    private readonly SqliteConnection _connection;

    private AuthTestDatabase(SqliteConnection connection, AuthDbContext db)
    {
        _connection = connection;
        Db = db;
    }

    public AuthDbContext Db { get; }

    public static async Task<AuthTestDatabase> CreateAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AuthDbContext>()
            .UseSqlite(connection)
            .Options;
        var db = new AuthDbContext(options);
        await db.Database.EnsureCreatedAsync();
        return new AuthTestDatabase(connection, db);
    }

    public async ValueTask DisposeAsync()
    {
        await Db.DisposeAsync();
        await _connection.DisposeAsync();
    }
}

internal sealed class BakeryTestDatabase : IAsyncDisposable
{
    private readonly SqliteConnection _connection;

    private BakeryTestDatabase(SqliteConnection connection, SqliteBakeryDbContext db)
    {
        _connection = connection;
        Db = db;
    }

    public SqliteBakeryDbContext Db { get; }

    public static async Task<BakeryTestDatabase> CreateAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<BakeryDbContext>()
            .UseSqlite(connection)
            .UseSnakeCaseNamingConvention()
            .Options;
        var db = new SqliteBakeryDbContext(options);
        await db.Database.EnsureCreatedAsync();
        return new BakeryTestDatabase(connection, db);
    }

    public async ValueTask DisposeAsync()
    {
        await Db.DisposeAsync();
        await _connection.DisposeAsync();
    }
}

internal sealed class SqliteBakeryDbContext(DbContextOptions<BakeryDbContext> options)
    : BakeryDbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        var converter = new ValueConverter<JsonDocument, string>(
            value => value.RootElement.GetRawText(),
            value => JsonDocument.Parse(value, new JsonDocumentOptions()));
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties()
                         .Where(property => property.ClrType == typeof(JsonDocument)))
            {
                property.SetValueConverter(converter);
                property.SetColumnType("TEXT");
            }
        }

        modelBuilder.Entity<SBM.BprApi.Models.Order>()
            .Property(order => order.OrderNumber)
            .ValueGeneratedNever();
    }
}
