using LibraryManagementSystem.Models;
using LibraryManagementSystem.Services;
using LibraryManagementSystem.Tests.TestHelpers;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Tests;

public class FineServiceTests
{
    [Theory]
    [InlineData(-2, 0)]
    [InlineData(0, 0)]
    [InlineData(1, 5)]
    [InlineData(5, 25)]
    [InlineData(10, 50)]
    public async Task EstimateAndFinalizeFine_ShouldMatchExpectedRates(int daysLate, decimal expectedFine)
    {
        await using var scope = await TestDatabaseFactory.CreateAsync(seedCatalog: false);
        var dueDate = new DateOnly(2026, 6, 15);
        var returnOrCheckDate = dueDate.AddDays(daysLate);

        var estimated = scope.FineService.EstimateFine(dueDate, returnOrCheckDate);
        var finalized = scope.FineService.CalculateFinalizedFine(dueDate, returnOrCheckDate);

        Assert.Equal(expectedFine, estimated);
        Assert.Equal(expectedFine, finalized);
    }

    [Fact]
    public async Task GetReportsAsync_ShouldEstimateOverdueFineWithoutMutatingDatabase()
    {
        await using var scope = await TestDatabaseFactory.CreateAsync(seedCatalog: true);
        var student = await scope.Db.Students.FirstAsync(s => s.StudentCode == "S001");
        var book = await scope.Db.Books.FirstAsync(b => b.BookCode == "B001");

        var today = new DateOnly(2026, 6, 20);
        var overdueRecord = new BorrowRecord
        {
            RecordCode = "R9001",
            StudentId = student.Id,
            BookId = book.Id,
            IssueDate = today.AddDays(-19),
            DueDate = today.AddDays(-5),
            IsReturned = false,
            FineAmount = 0m
        };
        scope.Db.BorrowRecords.Add(overdueRecord);
        await scope.Db.SaveChangesAsync();

        var reportService = new ReportService(scope.Db, scope.FineService);
        var report = await reportService.GetReportsAsync(asOfDate: today);

        Assert.Single(report.OverdueRecords);
        Assert.Equal(5, report.OverdueRecords[0].OverdueDays);
        Assert.Equal(25.00m, report.OverdueRecords[0].EstimatedFine);
        Assert.Equal(0m, report.Stats.TotalFinesAssessed);
        Assert.Equal(25.00m, report.Stats.EstimatedAccruedFines);

        // Verify persisted database value was NOT mutated
        scope.Db.ChangeTracker.Clear();
        var reloaded = await scope.Db.BorrowRecords.FirstAsync(r => r.RecordCode == "R9001");
        Assert.Equal(0m, reloaded.FineAmount);
        Assert.False(reloaded.IsReturned);
    }
}
