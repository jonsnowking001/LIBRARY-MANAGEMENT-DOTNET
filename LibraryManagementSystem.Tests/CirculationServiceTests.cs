using LibraryManagementSystem.Services;
using LibraryManagementSystem.Tests.TestHelpers;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Tests;

public class CirculationServiceTests
{
    [Fact]
    public async Task IssueBookAsync_AvailableBook_ShouldDecrementCopiesAndCreateBorrowRecord()
    {
        await using var scope = await TestDatabaseFactory.CreateAsync();
        var circulation = new CirculationService(scope.Db, scope.IdGenerator, scope.FineService);

        var issueDate = new DateOnly(2026, 6, 1);
        var before = (await scope.Db.Books.FirstAsync(b => b.BookCode == "B010")).AvailableCopies;

        var result = await circulation.IssueBookAsync("S001", "B010", issueDate);

        Assert.True(result.Succeeded);
        Assert.NotNull(result.Data);
        Assert.Equal(issueDate, result.Data.IssueDate);
        Assert.Equal(issueDate.AddDays(14), result.Data.DueDate);
        Assert.False(result.Data.IsReturned);

        var after = (await scope.Db.Books.FirstAsync(b => b.BookCode == "B010")).AvailableCopies;
        Assert.Equal(before - 1, after);
    }

    [Fact]
    public async Task IssueBookAsync_UnavailableBook_ShouldReject()
    {
        await using var scope = await TestDatabaseFactory.CreateAsync();
        var circulation = new CirculationService(scope.Db, scope.IdGenerator, scope.FineService);

        // B010 has 1 copy
        var first = await circulation.IssueBookAsync("S001", "B010");
        Assert.True(first.Succeeded);

        var second = await circulation.IssueBookAsync("S002", "B010");
        Assert.False(second.Succeeded);
        Assert.Contains("No copies", second.ErrorMessage);
    }

    [Fact]
    public async Task IssueBookAsync_SameBookToSameStudent_ShouldRejectDuplicateActiveIssue()
    {
        await using var scope = await TestDatabaseFactory.CreateAsync();
        var circulation = new CirculationService(scope.Db, scope.IdGenerator, scope.FineService);

        Assert.True((await circulation.IssueBookAsync("S001", "B001")).Succeeded);

        var dup = await circulation.IssueBookAsync("S001", "B001");
        Assert.False(dup.Succeeded);
        Assert.Contains("already has", dup.ErrorMessage);
    }

    [Fact]
    public async Task IssueBookAsync_ExceedingMaxBorrowLimit_ShouldReject()
    {
        await using var scope = await TestDatabaseFactory.CreateAsync();
        var circulation = new CirculationService(scope.Db, scope.IdGenerator, scope.FineService);

        Assert.True((await circulation.IssueBookAsync("S001", "B001")).Succeeded);
        Assert.True((await circulation.IssueBookAsync("S001", "B002")).Succeeded);
        Assert.True((await circulation.IssueBookAsync("S001", "B003")).Succeeded);

        var fourth = await circulation.IssueBookAsync("S001", "B004");
        Assert.False(fourth.Succeeded);
        Assert.Contains("Borrow limit reached", fourth.ErrorMessage);
    }

    [Fact]
    public async Task ReturnBookAsync_OnTime_ShouldRestoreCopyWithZeroFine()
    {
        await using var scope = await TestDatabaseFactory.CreateAsync();
        var circulation = new CirculationService(scope.Db, scope.IdGenerator, scope.FineService);

        var issueDate = new DateOnly(2026, 6, 1);
        await circulation.IssueBookAsync("S002", "B001", issueDate);

        var beforeReturn = (await scope.Db.Books.FirstAsync(b => b.BookCode == "B001")).AvailableCopies;
        var returnResult = await circulation.ReturnBookAsync("S002", "B001", issueDate.AddDays(10));

        Assert.True(returnResult.Succeeded);
        Assert.Equal(0m, returnResult.Data!.FinalizedFine);

        var afterReturn = (await scope.Db.Books.FirstAsync(b => b.BookCode == "B001")).AvailableCopies;
        Assert.Equal(beforeReturn + 1, afterReturn);
    }

    [Fact]
    public async Task ReturnBookAsync_Overdue_ShouldFinalizeFineAndPreventDoubleReturn()
    {
        await using var scope = await TestDatabaseFactory.CreateAsync();
        var circulation = new CirculationService(scope.Db, scope.IdGenerator, scope.FineService);

        var issueDate = new DateOnly(2026, 6, 1);
        await circulation.IssueBookAsync("S002", "B001", issueDate); // Due 2026-06-15

        // Return 4 days late -> 4 * ₹5 = ₹20
        var returnResult = await circulation.ReturnBookAsync("S002", "B001", issueDate.AddDays(18));
        Assert.True(returnResult.Succeeded);
        Assert.Equal(20m, returnResult.Data!.FinalizedFine);

        // Second return attempt must be blocked
        var doubleReturn = await circulation.ReturnBookAsync("S002", "B001", issueDate.AddDays(18));
        Assert.False(doubleReturn.Succeeded);
        Assert.Contains("already returned", doubleReturn.ErrorMessage);
    }

    [Fact]
    public async Task ReturnBookAsync_NotBorrowed_ShouldReturnHelpfulError()
    {
        await using var scope = await TestDatabaseFactory.CreateAsync();
        var circulation = new CirculationService(scope.Db, scope.IdGenerator, scope.FineService);

        var result = await circulation.ReturnBookAsync("S001", "B002");
        Assert.False(result.Succeeded);
        Assert.Contains("has not borrowed", result.ErrorMessage);
    }
}
