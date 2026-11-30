using LibraryManagementSystem.Services;
using LibraryManagementSystem.Tests.TestHelpers;
using LibraryManagementSystem.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Tests;

public class BookServiceTests
{
    [Fact]
    public async Task CreateAsync_ValidBook_ShouldPersistAndInitializeAvailability()
    {
        await using var scope = await TestDatabaseFactory.CreateAsync();
        var service = new BookService(scope.Db, scope.IdGenerator);

        var result = await service.CreateAsync(new BookFormViewModel
        {
            Title = "Clean Architecture",
            Author = "Robert C. Martin",
            Category = "Technology",
            Isbn = "978-0-13-449416-6",
            Publisher = "Prentice Hall",
            PublicationYear = 2017,
            TotalCopies = 4
        });

        Assert.True(result.Succeeded);
        Assert.NotNull(result.Data);
        Assert.Equal(4, result.Data.TotalCopies);
        Assert.Equal(4, result.Data.AvailableCopies);
        Assert.StartsWith("B", result.Data.BookCode);
    }

    [Theory]
    [InlineData("", "Author", "Technology", 2)]
    [InlineData("Title", "", "Technology", 2)]
    [InlineData("Title", "Author", "", 2)]
    [InlineData("Title", "Author", "Technology", 0)]
    [InlineData("Title", "Author", "Technology", -3)]
    [InlineData("Title", "Author", "Technology", 1001)]
    public async Task CreateAsync_InvalidInput_ShouldFailValidation(string title, string author, string category, int copies)
    {
        await using var scope = await TestDatabaseFactory.CreateAsync(seedCatalog: false);
        var service = new BookService(scope.Db, scope.IdGenerator);

        var result = await service.CreateAsync(new BookFormViewModel
        {
            Title = title,
            Author = author,
            Category = category,
            TotalCopies = copies
        });

        Assert.False(result.Succeeded);
        Assert.NotNull(result.ErrorMessage);
    }

    [Fact]
    public async Task CreateAsync_DuplicateIsbn_ShouldBeRejected()
    {
        await using var scope = await TestDatabaseFactory.CreateAsync();
        var service = new BookService(scope.Db, scope.IdGenerator);

        var result = await service.CreateAsync(new BookFormViewModel
        {
            Title = "Duplicate ISBN Book",
            Author = "Test Author",
            Category = "Technology",
            Isbn = "978-0-13-235088-4", // Clean Code ISBN from seed
            TotalCopies = 1
        });

        Assert.False(result.Succeeded);
        Assert.Contains("ISBN", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetCatalogAsync_SearchAndFilters_ShouldFilterAccurately()
    {
        await using var scope = await TestDatabaseFactory.CreateAsync();
        var bookService = new BookService(scope.Db, scope.IdGenerator);
        var circulation = new CirculationService(scope.Db, scope.IdGenerator, scope.FineService);

        await circulation.IssueBookAsync("S001", "B010"); // B010 only has 1 copy -> becomes 0 available

        var searchResult = await bookService.GetCatalogAsync("Cormen", "all", null);
        Assert.Single(searchResult.Books);
        Assert.Equal("Data Structures & Algorithms", searchResult.Books[0].Title);

        var issuedResult = await bookService.GetCatalogAsync(null, "issued", null);
        Assert.Single(issuedResult.Books);
        Assert.Equal("B010", issuedResult.Books[0].BookCode);

        var availableResult = await bookService.GetCatalogAsync(null, "available", null);
        Assert.DoesNotContain(availableResult.Books, b => b.BookCode == "B010");
    }

    [Fact]
    public async Task UpdateAsync_ReducingTotalBelowIssued_ShouldFail()
    {
        await using var scope = await TestDatabaseFactory.CreateAsync();
        var bookService = new BookService(scope.Db, scope.IdGenerator);
        var circulation = new CirculationService(scope.Db, scope.IdGenerator, scope.FineService);

        await circulation.IssueBookAsync("S001", "B002"); // B002 has 2 copies, 1 issued
        await circulation.IssueBookAsync("S002", "B002"); // now 2 issued

        var b2 = await scope.Db.Books.FirstAsync(b => b.BookCode == "B002");
        var updateResult = await bookService.UpdateAsync(b2.Id, new BookFormViewModel
        {
            Title = b2.Title,
            Author = b2.Author,
            Category = b2.Category,
            Isbn = b2.Isbn,
            TotalCopies = 1
        });

        Assert.False(updateResult.Succeeded);
        Assert.Contains("currently issued", updateResult.ErrorMessage);
    }

    [Fact]
    public async Task DeleteAsync_AvailableBookSucceeds_IssuedBookBlocked()
    {
        await using var scope = await TestDatabaseFactory.CreateAsync();
        var bookService = new BookService(scope.Db, scope.IdGenerator);
        var circulation = new CirculationService(scope.Db, scope.IdGenerator, scope.FineService);

        var b10 = await scope.Db.Books.FirstAsync(b => b.BookCode == "B010");
        var b01 = await scope.Db.Books.FirstAsync(b => b.BookCode == "B001");

        // Delete unborrowed B010 succeeds
        var delOk = await bookService.DeleteAsync(b10.Id);
        Assert.True(delOk.Succeeded);
        Assert.Null(await scope.Db.Books.FirstOrDefaultAsync(b => b.Id == b10.Id));

        // Issue B001 and verify deletion is blocked
        await circulation.IssueBookAsync("S001", "B001");
        var delBlocked = await bookService.DeleteAsync(b01.Id);
        Assert.False(delBlocked.Succeeded);
        Assert.Contains("currently issued", delBlocked.ErrorMessage);
    }
}
