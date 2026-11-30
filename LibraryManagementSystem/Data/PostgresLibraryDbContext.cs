using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LibraryManagementSystem.Data;

/// <summary>
/// PostgreSQL-specific DbContext deriving the complete model from LibraryDbContext
/// so PostgreSQL keeps its own dedicated EF Core migrations cleanly separated from
/// SQLite development/test migrations.
/// </summary>
public sealed class PostgresLibraryDbContext : LibraryDbContext
{
    public PostgresLibraryDbContext(DbContextOptions<PostgresLibraryDbContext> options)
        : base(options)
    {
    }
}

public sealed class PostgresLibraryDbContextFactory : IDesignTimeDbContextFactory<PostgresLibraryDbContext>
{
    public PostgresLibraryDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<PostgresLibraryDbContext>();
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            optionsBuilder.UseNpgsql();
        }
        else
        {
            optionsBuilder.UseNpgsql(connectionString);
        }

        return new PostgresLibraryDbContext(optionsBuilder.Options);
    }
}
