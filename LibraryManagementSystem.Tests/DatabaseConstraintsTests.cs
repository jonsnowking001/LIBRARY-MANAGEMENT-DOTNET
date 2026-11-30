using LibraryManagementSystem.Data;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.Tests.TestHelpers;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Tests;

public class DatabaseConstraintsTests
{
    [Fact]
    public async Task SeedSampleCatalogAsync_ShouldBeIdempotent()
    {
        await using var scope = await TestDatabaseFactory.CreateAsync(seedCatalog: true);
        var bookCount = await scope.Db.Books.CountAsync();
        var studentCount = await scope.Db.Students.CountAsync();

        await DbInitializer.SeedSampleCatalogAsync(scope.Db);

        Assert.Equal(bookCount, await scope.Db.Books.CountAsync());
        Assert.Equal(studentCount, await scope.Db.Students.CountAsync());
    }

    [Fact]
    public async Task UniqueConstraints_DuplicateRollNumber_ShouldThrowDbUpdateException()
    {
        await using var scope = await TestDatabaseFactory.CreateAsync(seedCatalog: true);

        scope.Db.Students.Add(new Student
        {
            StudentCode = "S999",
            Name = "Collision Test",
            RollNumber = "CS2024001", // already seeded
            Branch = "Computer Science"
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => scope.Db.SaveChangesAsync());
    }

    [Fact]
    public async Task CheckConstraint_NegativeAvailableCopies_ShouldThrowDbUpdateException()
    {
        await using var scope = await TestDatabaseFactory.CreateAsync(seedCatalog: true);
        var book = await scope.Db.Books.FirstAsync(b => b.BookCode == "B010");
        book.AvailableCopies = -1;

        await Assert.ThrowsAsync<DbUpdateException>(() => scope.Db.SaveChangesAsync());
    }

    [Fact]
    public async Task CheckConstraint_AvailableExceedingTotal_ShouldThrowDbUpdateException()
    {
        await using var scope = await TestDatabaseFactory.CreateAsync(seedCatalog: true);
        var book = await scope.Db.Books.FirstAsync(b => b.BookCode == "B010");
        book.AvailableCopies = book.TotalCopies + 1;

        await Assert.ThrowsAsync<DbUpdateException>(() => scope.Db.SaveChangesAsync());
    }

    [Fact]
    public async Task IdGenerator_AfterDeletion_ShouldNeverCollide()
    {
        await using var scope = await TestDatabaseFactory.CreateAsync(seedCatalog: true);

        // Delete a middle record (B005) while B010 still exists
        var middleBook = await scope.Db.Books.FirstAsync(b => b.BookCode == "B005");
        scope.Db.Books.Remove(middleBook);
        await scope.Db.SaveChangesAsync();

        var nextCode = await scope.IdGenerator.NextBookCodeAsync();
        Assert.Matches(@"^B\d{3,}$", nextCode);
        Assert.Equal("B011", nextCode);
        Assert.Null(await scope.Db.Books.FirstOrDefaultAsync(b => b.BookCode == nextCode));
    }
}
