using LibraryManagementSystem.Services;
using LibraryManagementSystem.Tests.TestHelpers;
using LibraryManagementSystem.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Tests;

public class StudentServiceTests
{
    [Fact]
    public async Task CreateAsync_ValidStudent_ShouldNormalizeRollNumberAndGenerateCode()
    {
        await using var scope = await TestDatabaseFactory.CreateAsync();
        var service = new StudentService(scope.Db, scope.IdGenerator, scope.FineService);

        var result = await service.CreateAsync(new StudentFormViewModel
        {
            Name = "Neha Gupta",
            RollNumber = "cs2026101",
            Branch = "Computer Science",
            Email = "neha@library.edu"
        });

        Assert.True(result.Succeeded);
        Assert.NotNull(result.Data);
        Assert.Equal("CS2026101", result.Data.RollNumber);
        Assert.StartsWith("S", result.Data.StudentCode);
    }

    [Fact]
    public async Task CreateAsync_DuplicateRollNumberCaseInsensitive_ShouldFail()
    {
        await using var scope = await TestDatabaseFactory.CreateAsync();
        var service = new StudentService(scope.Db, scope.IdGenerator, scope.FineService);

        var result = await service.CreateAsync(new StudentFormViewModel
        {
            Name = "Duplicate Student",
            RollNumber = "cs2024001", // matches seeded Aarav Sharma
            Branch = "Computer Science"
        });

        Assert.False(result.Succeeded);
        Assert.Contains("already registered", result.ErrorMessage);
    }

    [Fact]
    public async Task CreateAsync_MissingFields_ShouldFail()
    {
        await using var scope = await TestDatabaseFactory.CreateAsync(seedCatalog: false);
        var service = new StudentService(scope.Db, scope.IdGenerator, scope.FineService);

        var result = await service.CreateAsync(new StudentFormViewModel
        {
            Name = " ",
            RollNumber = "CS999",
            Branch = "Computer Science"
        });

        Assert.False(result.Succeeded);
        Assert.Contains("required", result.ErrorMessage);
    }

    [Fact]
    public async Task SearchAndGetDetailsAsync_ShouldReturnMatchingStudentAndBorrowHistory()
    {
        await using var scope = await TestDatabaseFactory.CreateAsync();
        var studentService = new StudentService(scope.Db, scope.IdGenerator, scope.FineService);
        var circulation = new CirculationService(scope.Db, scope.IdGenerator, scope.FineService);

        await circulation.IssueBookAsync("S001", "B001");

        var search = await studentService.GetStudentsAsync("Aarav");
        Assert.Single(search.Students);
        Assert.Equal(1, search.Students[0].ActiveBorrowCount);

        var s1 = await scope.Db.Students.FirstAsync(s => s.StudentCode == "S001");
        var details = await studentService.GetDetailsAsync(s1.Id);

        Assert.NotNull(details);
        Assert.Equal("Aarav Sharma", details.Name);
        Assert.Single(details.CurrentlyIssued);
        Assert.Single(details.History);
    }
}
