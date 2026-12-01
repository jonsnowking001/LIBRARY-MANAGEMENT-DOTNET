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
            .OrderByDescending(r => r.Id)
            .Take(5)
            .Select(r => new
            {
                r.RecordCode,
                r.StudentId,
                StudentCode = r.Student.StudentCode,
                StudentName = r.Student.Name,
                BookCode = r.Book.BookCode,
                BookTitle = r.Book.Title,
                r.IssueDate,
                r.DueDate,
                r.ReturnDate,
                r.IsReturned,
                r.FineAmount
            })
            .ToListAsync(cancellationToken);

        var recentViewModels = recent.Select(r => new RecentTransactionViewModel
        {
            RecordCode = r.RecordCode,
            StudentId = r.StudentId,
            StudentCode = r.StudentCode,
            StudentName = r.StudentName,
            BookCode = r.BookCode,
            BookTitle = r.BookTitle,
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

        // Fetch projected columns once to satisfy both stats computation and distribution/table views without redundant roundtrips
        var allBooks = await _db.Books.AsNoTracking()
            .OrderBy(b => b.Id)
            .Select(b => new
            {
                b.Id,
                b.BookCode,
                b.Title,
                b.Author,
                b.Category,
                b.TotalCopies,
                b.AvailableCopies
            })
            .ToListAsync(cancellationToken);

        var studentBranches = await _db.Students.AsNoTracking()
            .Select(s => s.Branch)
            .ToListAsync(cancellationToken);

        var allRecords = await _db.BorrowRecords.AsNoTracking()
            .OrderByDescending(r => r.Id)
            .Select(r => new
            {
                r.RecordCode,
                r.StudentId,
                StudentCode = r.Student.StudentCode,
                StudentName = r.Student.Name,
                BookCode = r.Book.BookCode,
                BookTitle = r.Book.Title,
                r.IssueDate,
                r.DueDate,
                r.ReturnDate,
                r.IsReturned,
                r.FineAmount
            })
            .ToListAsync(cancellationToken);

        var activeRecords = allRecords.Where(r => !r.IsReturned).ToList();
        var overdueRecords = activeRecords.Where(r => r.DueDate < today).OrderBy(r => r.DueDate).ToList();
        var returnedRecords = allRecords.Where(r => r.IsReturned).ToList();

        var stats = new LibraryStatsViewModel
        {
            TotalBookTitles = allBooks.Count,
            TotalCopies = allBooks.Sum(b => b.TotalCopies),
            AvailableCopies = allBooks.Sum(b => b.AvailableCopies),
            IssuedCopies = allBooks.Sum(b => b.TotalCopies - b.AvailableCopies),
            TotalStudents = studentBranches.Count,
            ActiveBorrows = activeRecords.Count,
            OverdueBooks = overdueRecords.Count,
            TotalTransactions = allRecords.Count,
            ReturnedTransactions = returnedRecords.Count,
            TotalFinesAssessed = returnedRecords.Sum(r => r.FineAmount),
            EstimatedAccruedFines = overdueRecords.Sum(r => _fineService.EstimateFine(r.DueDate, today))
        };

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

        var totalStudentsCount = Math.Max(1, studentBranches.Count);
        var branchDistribution = studentBranches
            .GroupBy(branch => branch)
            .OrderByDescending(g => g.Count())
            .Select(g => new DistributionItemViewModel
            {
                Label = g.Key,
                Count = g.Count(),
                Percentage = (int)Math.Round(g.Count() * 100.0 / totalStudentsCount)
            })
            .ToList();

        var overdueViewModels = overdueRecords
            .Select(r => new OverdueReportItemViewModel
            {
                RecordCode = r.RecordCode,
                StudentId = r.StudentId,
                StudentCode = r.StudentCode,
                StudentName = r.StudentName,
                BookCode = r.BookCode,
                BookTitle = r.BookTitle,
                IssueDate = r.IssueDate,
                DueDate = r.DueDate,
                OverdueDays = _fineService.CalculateOverdueDays(r.DueDate, today),
                EstimatedFine = _fineService.EstimateFine(r.DueDate, today)
            })
            .ToList();

        var issuedViewModels = activeRecords
            .OrderBy(r => r.DueDate)
            .Select(r => new ActiveBorrowItemViewModel
            {
                RecordCode = r.RecordCode,
                StudentCode = r.StudentCode,
                StudentName = r.StudentName,
                BookCode = r.BookCode,
                BookTitle = r.BookTitle,
                IssueDate = r.IssueDate,
                DueDate = r.DueDate,
                DaysUntilDue = _fineService.DaysUntilDue(r.DueDate, today),
                EstimatedFine = _fineService.EstimateFine(r.DueDate, today)
            })
            .ToList();

        var returnedViewModels = returnedRecords
            .Select(r => new RecentTransactionViewModel
            {
                RecordCode = r.RecordCode,
                StudentId = r.StudentId,
                StudentCode = r.StudentCode,
                StudentName = r.StudentName,
                BookCode = r.BookCode,
                BookTitle = r.BookTitle,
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
                IssuedCopies = b.TotalCopies - b.AvailableCopies
            })
            .ToList();

        return new ReportsViewModel
        {
            Stats = stats,
            CategoryDistribution = categoryDistribution,
            BranchDistribution = branchDistribution,
            OverdueRecords = overdueViewModels,
            IssuedRecords = issuedViewModels,
            ReturnedRecords = returnedViewModels,
            BookAvailability = bookAvailability
        };
    }
}
