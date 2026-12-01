using LibraryManagementSystem.Data;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Services;

public sealed record ReturnReceipt(
    string RecordCode,
    string StudentName,
    string BookTitle,
    DateOnly ReturnDate,
    decimal FinalizedFine);

public interface ICirculationService
{
    Task<IssueBookViewModel> GetIssuePageDataAsync(CancellationToken cancellationToken = default);
    Task<ReturnBookViewModel> GetReturnPageDataAsync(DateOnly? asOfDate = null, CancellationToken cancellationToken = default);
    Task<ServiceResult<BorrowRecord>> IssueBookAsync(string studentCode, string bookCode, DateOnly? issueDate = null, CancellationToken cancellationToken = default);
    Task<ServiceResult<ReturnReceipt>> ReturnBookAsync(string studentCode, string bookCode, DateOnly? returnDate = null, CancellationToken cancellationToken = default);
}

public sealed class CirculationService : ICirculationService
{
    private readonly LibraryDbContext _db;
    private readonly ILibraryIdGenerator _idGenerator;
    private readonly IFineService _fineService;

    public CirculationService(LibraryDbContext db, ILibraryIdGenerator idGenerator, IFineService fineService)
    {
        _db = db;
        _idGenerator = idGenerator;
        _fineService = fineService;
    }

    public async Task<IssueBookViewModel> GetIssuePageDataAsync(CancellationToken cancellationToken = default)
    {
        var availableBooks = await _db.Books.AsNoTracking()
            .Where(b => b.AvailableCopies > 0)
            .OrderBy(b => b.Id)
            .ToListAsync(cancellationToken);

        var eligibleStudents = await _db.Students.AsNoTracking()
            .OrderBy(s => s.Id)
            .Select(s => new StudentCardViewModel
            {
                Id = s.Id,
                StudentCode = s.StudentCode,
                Name = s.Name,
                RollNumber = s.RollNumber,
                Branch = s.Branch,
                ActiveBorrowCount = s.BorrowRecords.Count(r => !r.IsReturned),
                MaxBorrowLimit = _fineService.MaxBorrowLimit
            })
            .Where(s => s.ActiveBorrowCount < _fineService.MaxBorrowLimit)
            .ToListAsync(cancellationToken);

        return new IssueBookViewModel
        {
            LoanPeriodDays = _fineService.LoanPeriodDays,
            MaxBorrowLimit = _fineService.MaxBorrowLimit,
            FinePerDay = _fineService.FinePerDay,
            AvailableBooks = availableBooks,
            EligibleStudents = eligibleStudents
        };
    }

    public async Task<ReturnBookViewModel> GetReturnPageDataAsync(DateOnly? asOfDate = null, CancellationToken cancellationToken = default)
    {
        var referenceDate = asOfDate ?? DateOnly.FromDateTime(DateTime.Today);

        var activeRecords = await _db.BorrowRecords.AsNoTracking()
            .Where(r => !r.IsReturned)
            .OrderBy(r => r.DueDate)
            .Select(r => new
            {
                r.RecordCode,
                StudentCode = r.Student.StudentCode,
                StudentName = r.Student.Name,
                BookCode = r.Book.BookCode,
                BookTitle = r.Book.Title,
                r.IssueDate,
                r.DueDate
            })
            .ToListAsync(cancellationToken);

        var items = activeRecords.Select(r => new ActiveBorrowItemViewModel
        {
            RecordCode = r.RecordCode,
            StudentCode = r.StudentCode,
            StudentName = r.StudentName,
            BookCode = r.BookCode,
            BookTitle = r.BookTitle,
            IssueDate = r.IssueDate,
            DueDate = r.DueDate,
            DaysUntilDue = _fineService.DaysUntilDue(r.DueDate, referenceDate),
            EstimatedFine = _fineService.EstimateFine(r.DueDate, referenceDate)
        }).ToList();

        return new ReturnBookViewModel
        {
            ActiveRecords = items
        };
    }

    public async Task<ServiceResult<BorrowRecord>> IssueBookAsync(
        string studentCode,
        string bookCode,
        DateOnly? issueDate = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedStudentCode = (studentCode ?? string.Empty).Trim().ToUpperInvariant();
        var normalizedBookCode = (bookCode ?? string.Empty).Trim().ToUpperInvariant();

        if (string.IsNullOrWhiteSpace(normalizedStudentCode) || string.IsNullOrWhiteSpace(normalizedBookCode))
        {
            return ServiceResult<BorrowRecord>.Fail("Both student and book must be selected.");
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

        var student = await _db.Students
            .FirstOrDefaultAsync(s => s.StudentCode.ToUpper() == normalizedStudentCode, cancellationToken);

        if (student is null)
        {
            return ServiceResult<BorrowRecord>.Fail($"Student '{normalizedStudentCode}' not found.");
        }

        var book = await _db.Books
            .FirstOrDefaultAsync(b => b.BookCode.ToUpper() == normalizedBookCode, cancellationToken);

        if (book is null)
        {
            return ServiceResult<BorrowRecord>.Fail($"Book '{normalizedBookCode}' not found.");
        }

        var alreadyBorrowed = await _db.BorrowRecords
            .AnyAsync(r => r.StudentId == student.Id && r.BookId == book.Id && !r.IsReturned, cancellationToken);

        if (alreadyBorrowed)
        {
            return ServiceResult<BorrowRecord>.Fail($"Student '{student.Name}' already has '{book.Title}' issued.");
        }

        var activeCount = await _db.BorrowRecords
            .CountAsync(r => r.StudentId == student.Id && !r.IsReturned, cancellationToken);

        if (activeCount >= _fineService.MaxBorrowLimit)
        {
            return ServiceResult<BorrowRecord>.Fail($"Borrow limit reached ({_fineService.MaxBorrowLimit} books max).");
        }

        if (book.AvailableCopies <= 0)
        {
            return ServiceResult<BorrowRecord>.Fail($"No copies of '{book.Title}' available.");
        }

        var today = issueDate ?? DateOnly.FromDateTime(DateTime.Today);
        book.AvailableCopies -= 1;
        book.UpdatedAtUtc = DateTime.UtcNow;

        var record = new BorrowRecord
        {
            RecordCode = await _idGenerator.NextRecordCodeAsync(cancellationToken),
            StudentId = student.Id,
            BookId = book.Id,
            IssueDate = today,
            DueDate = today.AddDays(_fineService.LoanPeriodDays),
            FineAmount = 0m,
            IsReturned = false,
            CreatedAtUtc = DateTime.UtcNow
        };

        _db.BorrowRecords.Add(record);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return ServiceResult<BorrowRecord>.Ok(record);
    }

    public async Task<ServiceResult<ReturnReceipt>> ReturnBookAsync(
        string studentCode,
        string bookCode,
        DateOnly? returnDate = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedStudentCode = (studentCode ?? string.Empty).Trim().ToUpperInvariant();
        var normalizedBookCode = (bookCode ?? string.Empty).Trim().ToUpperInvariant();

        if (string.IsNullOrWhiteSpace(normalizedStudentCode) || string.IsNullOrWhiteSpace(normalizedBookCode))
        {
            return ServiceResult<ReturnReceipt>.Fail("Student ID and Book ID are required.");
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

        var student = await _db.Students
            .FirstOrDefaultAsync(s => s.StudentCode.ToUpper() == normalizedStudentCode, cancellationToken);

        if (student is null)
        {
            return ServiceResult<ReturnReceipt>.Fail($"Student '{normalizedStudentCode}' not found.");
        }

        var book = await _db.Books
            .FirstOrDefaultAsync(b => b.BookCode.ToUpper() == normalizedBookCode, cancellationToken);

        if (book is null)
        {
            return ServiceResult<ReturnReceipt>.Fail($"Book '{normalizedBookCode}' not found.");
        }

        var activeRecord = await _db.BorrowRecords
            .FirstOrDefaultAsync(r => r.StudentId == student.Id && r.BookId == book.Id && !r.IsReturned, cancellationToken);

        if (activeRecord is null)
        {
            var previouslyReturned = await _db.BorrowRecords.AsNoTracking()
                .Where(r => r.StudentId == student.Id && r.BookId == book.Id && r.IsReturned)
                .OrderByDescending(r => r.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (previouslyReturned is not null)
            {
                return ServiceResult<ReturnReceipt>.Fail(
                    $"Book '{book.Title}' was already returned on {previouslyReturned.ReturnDate:yyyy-MM-dd}.");
            }

            return ServiceResult<ReturnReceipt>.Fail($"Student has not borrowed '{book.Title}'.");
        }

        var actualReturnDate = returnDate ?? DateOnly.FromDateTime(DateTime.Today);
        var finalizedFine = _fineService.CalculateFinalizedFine(activeRecord.DueDate, actualReturnDate);

        activeRecord.ReturnDate = actualReturnDate;
        activeRecord.IsReturned = true;
        activeRecord.FineAmount = finalizedFine;

        if (book.AvailableCopies < book.TotalCopies)
        {
            book.AvailableCopies += 1;
            book.UpdatedAtUtc = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return ServiceResult<ReturnReceipt>.Ok(new ReturnReceipt(
            activeRecord.RecordCode,
            student.Name,
            book.Title,
            actualReturnDate,
            finalizedFine));
    }
}
