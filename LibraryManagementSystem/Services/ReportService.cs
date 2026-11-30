using LibraryManagementSystem.Data;
using LibraryManagementSystem.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Services;

public interface IReportService
{
    Task<LibraryStatsViewModel> GetStatsAsync(DateOnly? asOfDate = null, CancellationToken cancellationToken = default);
    Task<DashboardViewModel> GetDashboardAsync(DateOnly? asOfDate = null, CancellationToken cancellationToken = default);
    Task<ReportsViewModel> GetReportsAsync(DateOnly? asOfDate = null, CancellationToken cancellationToken = default);
}

public sealed class ReportService : IReportService
{
    private readonly LibraryDbContext _db;
    private readonly IFineService _fineService;

    public ReportService(LibraryDbContext db, IFineService fineService)
    {
        _db = db;
        _fineService = fineService;
    }

    public async Task<LibraryStatsViewModel> GetStatsAsync(DateOnly? asOfDate = null, CancellationToken cancellationToken = default)
    {
        var today = asOfDate ?? DateOnly.FromDateTime(DateTime.Today);

        var books = await _db.Books.AsNoTracking()
            .Select(b => new { b.TotalCopies, b.AvailableCopies })
            .ToListAsync(cancellationToken);

        var totalStudents = await _db.Students.AsNoTracking().CountAsync(cancellationToken);

        var records = await _db.BorrowRecords.AsNoTracking()
            .Select(r => new { r.IsReturned, r.DueDate, r.FineAmount })
            .ToListAsync(cancellationToken);

        var activeRecords = records.Where(r => !r.IsReturned).ToList();
        var overdueRecords = activeRecords.Where(r => r.DueDate < today).ToList();
        var returnedRecords = records.Where(r => r.IsReturned).ToList();

        return new LibraryStatsViewModel
        {
            TotalBookTitles = books.Count,
            TotalCopies = books.Sum(b => b.TotalCopies),
            AvailableCopies = books.Sum(b => b.AvailableCopies),
            IssuedCopies = books.Sum(b => b.TotalCopies - b.AvailableCopies),
            TotalStudents = totalStudents,
            ActiveBorrows = activeRecords.Count,
            OverdueBooks = overdueRecords.Count,
            TotalTransactions = records.Count,
            ReturnedTransactions = returnedRecords.Count,
            TotalFinesAssessed = returnedRecords.Sum(r => r.FineAmount),
            EstimatedAccruedFines = overdueRecords.Sum(r => _fineService.EstimateFine(r.DueDate, today))
        };
    }

    public async Task<DashboardViewModel> GetDashboardAsync(DateOnly? asOfDate = null, CancellationToken cancellationToken = default)
    {
        var today = asOfDate ?? DateOnly.FromDateTime(DateTime.Today);
        var stats = await GetStatsAsync(today, cancellationToken);

        var recent = await _db.BorrowRecords.AsNoTracking()
            .Include(r => r.Student)
            .Include(r => r.Book)
            .OrderByDescending(r => r.Id)
            .Take(5)
            .ToListAsync(cancellationToken);

        var recentViewModels = recent.Select(r => new RecentTransactionViewModel
        {
            RecordCode = r.RecordCode,
            StudentId = r.StudentId,
            StudentCode = r.Student.StudentCode,
            StudentName = r.Student.Name,
            BookCode = r.Book.BookCode,
            BookTitle = r.Book.Title,
            IssueDate = r.IssueDate,
            DueDate = r.DueDate,
            ReturnDate = r.ReturnDate,
            IsReturned = r.IsReturned,
            DaysUntilDue = _fineService.DaysUntilDue(r.DueDate, today),
            FineAmount = r.FineAmount
        }).ToList();

        return new DashboardViewModel
        {
            Stats = stats,
            RecentTransactions = recentViewModels
        };
    }

    public async Task<ReportsViewModel> GetReportsAsync(DateOnly? asOfDate = null, CancellationToken cancellationToken = default)
    {
        var today = asOfDate ?? DateOnly.FromDateTime(DateTime.Today);
        var stats = await GetStatsAsync(today, cancellationToken);

        var allBooks = await _db.Books.AsNoTracking().OrderBy(b => b.Id).ToListAsync(cancellationToken);
        var allStudents = await _db.Students.AsNoTracking().ToListAsync(cancellationToken);
        var allRecords = await _db.BorrowRecords.AsNoTracking()
            .Include(r => r.Student)
            .Include(r => r.Book)
            .OrderByDescending(r => r.Id)
            .ToListAsync(cancellationToken);

        var totalBooksCount = Math.Max(1, allBooks.Count);
        var categoryDistribution = allBooks
            .GroupBy(b => b.Category)
            .OrderByDescending(g => g.Count())
            .Select(g => new DistributionItemViewModel
            {
                Label = g.Key,
                Count = g.Count(),
                Percentage = (int)Math.Round(g.Count() * 100.0 / totalBooksCount)
            })
            .ToList();

        var totalStudentsCount = Math.Max(1, allStudents.Count);
        var branchDistribution = allStudents
            .GroupBy(s => s.Branch)
            .OrderByDescending(g => g.Count())
            .Select(g => new DistributionItemViewModel
            {
                Label = g.Key,
                Count = g.Count(),
                Percentage = (int)Math.Round(g.Count() * 100.0 / totalStudentsCount)
            })
            .ToList();

        var overdueRecords = allRecords
            .Where(r => !r.IsReturned && r.DueDate < today)
            .OrderBy(r => r.DueDate)
            .Select(r => new OverdueReportItemViewModel
            {
                RecordCode = r.RecordCode,
                StudentId = r.StudentId,
                StudentCode = r.Student.StudentCode,
                StudentName = r.Student.Name,
                BookCode = r.Book.BookCode,
                BookTitle = r.Book.Title,
                IssueDate = r.IssueDate,
                DueDate = r.DueDate,
                OverdueDays = _fineService.CalculateOverdueDays(r.DueDate, today),
                EstimatedFine = _fineService.EstimateFine(r.DueDate, today)
            })
            .ToList();

        var issuedRecords = allRecords
            .Where(r => !r.IsReturned)
            .OrderBy(r => r.DueDate)
            .Select(r => new ActiveBorrowItemViewModel
            {
                RecordCode = r.RecordCode,
                StudentCode = r.Student.StudentCode,
                StudentName = r.Student.Name,
                BookCode = r.Book.BookCode,
                BookTitle = r.Book.Title,
                IssueDate = r.IssueDate,
                DueDate = r.DueDate,
                DaysUntilDue = _fineService.DaysUntilDue(r.DueDate, today),
                EstimatedFine = _fineService.EstimateFine(r.DueDate, today)
            })
            .ToList();

        var returnedRecords = allRecords
            .Where(r => r.IsReturned)
            .Select(r => new RecentTransactionViewModel
            {
                RecordCode = r.RecordCode,
                StudentId = r.StudentId,
                StudentCode = r.Student.StudentCode,
                StudentName = r.Student.Name,
                BookCode = r.Book.BookCode,
                BookTitle = r.Book.Title,
                IssueDate = r.IssueDate,
                DueDate = r.DueDate,
                ReturnDate = r.ReturnDate,
                IsReturned = r.IsReturned,
                DaysUntilDue = 0,
                FineAmount = r.FineAmount
            })
            .ToList();

        var bookAvailability = allBooks
            .Select(b => new BookAvailabilityItemViewModel
            {
                Id = b.Id,
                BookCode = b.BookCode,
                Title = b.Title,
                Author = b.Author,
                Category = b.Category,
                TotalCopies = b.TotalCopies,
                AvailableCopies = b.AvailableCopies,
                IssuedCopies = b.IssuedCopies
            })
            .ToList();

        return new ReportsViewModel
        {
            Stats = stats,
            CategoryDistribution = categoryDistribution,
            BranchDistribution = branchDistribution,
            OverdueRecords = overdueRecords,
            IssuedRecords = issuedRecords,
            ReturnedRecords = returnedRecords,
            BookAvailability = bookAvailability
        };
    }
}
