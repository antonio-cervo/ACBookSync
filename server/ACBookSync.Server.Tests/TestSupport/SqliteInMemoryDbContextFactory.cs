using ACBookSync.Core.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ACBookSync.Server.Tests.TestSupport;

/// <summary>
/// Fornisce un DbContext EF Core su Sqlite ":memory:" per i test: la connessione resta aperta
/// per tutta la vita del factory così più DbContext successivi (uno per "richiesta" simulata)
/// condividono lo stesso stato in memoria, come accadrebbe con un vero file su disco.
/// </summary>
public sealed class SqliteInMemoryDbContextFactory : IDisposable
{
    private readonly SqliteConnection _connection;

    public SqliteInMemoryDbContextFactory()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        using var context = CreateContext();
        context.Database.EnsureCreated();
    }

    public AcBookSyncDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AcBookSyncDbContext>()
            .UseSqlite(_connection)
            .Options;

        return new AcBookSyncDbContext(options);
    }

    public void Dispose() => _connection.Dispose();
}
