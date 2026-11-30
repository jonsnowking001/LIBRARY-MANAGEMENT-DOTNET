using LibraryManagementSystem.Configuration;
using LibraryManagementSystem.Data;
using LibraryManagementSystem.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LibraryManagementSystem.Tests.TestHelpers;

public sealed class TestDatabaseContextScope : IAsyncDisposable
{
    public SqliteConnection Connection { get; }
    public LibraryDbContext Db { get; }
    public IFineService FineService { get; }
    public ILibraryIdGenerator IdGenerator { get; }

    public TestDatabaseContextScope(SqliteConnection connection, LibraryDbContext db)
    {
        Connection = connection;
        Db = db;
        FineService = new FineService(Options.Create(new LibraryRulesOptions
        {
            LoanPeriodDays = 14,
            MaxBorrowLimit = 3,
            FinePerDay = 5.00m
        }));
        IdGenerator = new LibraryIdGenerator(db);
    }

    public async ValueTask DisposeAsync()
    {
        await Db.DisposeAsync();
        await Connection.DisposeAsync();
    }
}

public static class TestDatabaseFactory
{
    public static async Task<TestDatabaseContextScope> CreateAsync(bool seedCatalog = true)
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<LibraryDbContext>()
            .UseSqlite(connection)
            .Options;

        var db = new LibraryDbContext(options);
        await db.Database.MigrateAsync();

        if (seedCatalog)
        {
            await DbInitializer.SeedSampleCatalogAsync(db);
        }

        return new TestDatabaseContextScope(connection, db);
    }
}
