using LibraryManagementSystem.Data;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Services;

public interface IStudentService
{
    Task<StudentListViewModel> GetStudentsAsync(string? search, CancellationToken cancellationToken = default);
    Task<Student?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<StudentDetailViewModel?> GetDetailsAsync(int id, DateOnly? asOfDate = null, CancellationToken cancellationToken = default);
    Task<ServiceResult<Student>> CreateAsync(StudentFormViewModel model, CancellationToken cancellationToken = default);
    Task<ServiceResult<Student>> UpdateAsync(int id, StudentFormViewModel model, CancellationToken cancellationToken = default);
}

public sealed class StudentService : IStudentService
{
    private readonly LibraryDbContext _db;
    private readonly ILibraryIdGenerator _idGenerator;
    private readonly IFineService _fineService;

    public StudentService(LibraryDbContext db, ILibraryIdGenerator idGenerator, IFineService fineService)
    {
        _db = db;
        _idGenerator = idGenerator;
        _fineService = fineService;
    }

    public async Task<StudentListViewModel> GetStudentsAsync(string? search, CancellationToken cancellationToken = default)
    {
        var trimmed = (search ?? string.Empty).Trim();
        var query = _db.Students.AsNoTracking().AsQueryable();

        if (!string.IsNullOrEmpty(trimmed))
        {
            var term = trimmed.ToLower();
            query = query.Where(s =>
                s.Name.ToLower().Contains(term) ||
                s.RollNumber.ToLower().Contains(term) ||
                s.StudentCode.ToLower().Contains(term) ||
                s.Branch.ToLower().Contains(term));
        }

        var students = await query
            .OrderBy(s => s.Id)
            .Select(s => new StudentCardViewModel
            {
                Id = s.Id,
                StudentCode = s.StudentCode,
                Name = s.Name,
                RollNumber = s.RollNumber,
                Branch = s.Branch,
                Email = s.Email,
                ActiveBorrowCount = s.BorrowRecords.Count(r => !r.IsReturned),
                MaxBorrowLimit = _fineService.MaxBorrowLimit
            })
            .ToListAsync(cancellationToken);

        return new StudentListViewModel
        {
            Students = students,
            Search = trimmed,
            MaxBorrowLimit = _fineService.MaxBorrowLimit
        };
    }

    public async Task<Student?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _db.Students.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
    }

    public async Task<StudentDetailViewModel?> GetDetailsAsync(int id, DateOnly? asOfDate = null, CancellationToken cancellationToken = default)
    {
        var student = await _db.Students.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        if (student is null)
        {
            return null;
        }

        var referenceDate = asOfDate ?? DateOnly.FromDateTime(DateTime.Today);

        var records = await _db.BorrowRecords.AsNoTracking()
            .Where(r => r.StudentId == id)
            .OrderByDescending(r => r.Id)
            .Select(r => new
            {
                r.RecordCode,
                BookCode = r.Book.BookCode,
                BookTitle = r.Book.Title,
                r.IssueDate,
                r.DueDate,
                r.ReturnDate,
                r.IsReturned,
                r.FineAmount
            })
            .ToListAsync(cancellationToken);

        var history = records.Select(r => new StudentBorrowHistoryItemViewModel
        {
            RecordCode = r.RecordCode,
            BookCode = r.BookCode,
            BookTitle = r.BookTitle,
            IssueDate = r.IssueDate,
            DueDate = r.DueDate,
            ReturnDate = r.ReturnDate,
            IsReturned = r.IsReturned,
            FinalizedFine = r.FineAmount,
            EstimatedFine = r.IsReturned ? r.FineAmount : _fineService.EstimateFine(r.DueDate, referenceDate),
            DaysUntilDue = _fineService.DaysUntilDue(r.DueDate, referenceDate)
        }).ToList();

        var currentlyIssued = history.Where(h => !h.IsReturned).ToList();

        return new StudentDetailViewModel
        {
            Id = student.Id,
            StudentCode = student.StudentCode,
            Name = student.Name,
            RollNumber = student.RollNumber,
            Branch = student.Branch,
            Email = student.Email,
            ActiveBorrowCount = currentlyIssued.Count,
            MaxBorrowLimit = _fineService.MaxBorrowLimit,
            TotalFinesAssessed = records.Where(r => r.IsReturned).Sum(r => r.FineAmount),
            CurrentlyIssued = currentlyIssued,
            History = history
        };
    }

    public async Task<ServiceResult<Student>> CreateAsync(StudentFormViewModel model, CancellationToken cancellationToken = default)
    {
        var name = (model.Name ?? string.Empty).Trim();
        var roll = (model.RollNumber ?? string.Empty).Trim().ToUpperInvariant();
        var branch = (model.Branch ?? string.Empty).Trim();
        var email = string.IsNullOrWhiteSpace(model.Email) ? null : model.Email.Trim();

        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(roll) || string.IsNullOrWhiteSpace(branch))
        {
            return ServiceResult<Student>.Fail("Student name, roll number, and branch are required.");
        }

        if (name.Length > 200 || roll.Length > 50 || branch.Length > 100)
        {
            return ServiceResult<Student>.Fail("One or more fields exceed the maximum allowed length.");
        }

        var existing = await _db.Students.AsNoTracking()
            .FirstOrDefaultAsync(s => s.RollNumber.ToUpper() == roll, cancellationToken);

        if (existing is not null)
        {
            return ServiceResult<Student>.Fail(
                $"Roll number '{roll}' is already registered (assigned to {existing.Name}).");
        }

        var now = DateTime.UtcNow;
        var student = new Student
        {
            StudentCode = await _idGenerator.NextStudentCodeAsync(cancellationToken),
            Name = name,
            RollNumber = roll,
            Branch = branch,
            Email = email,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        _db.Students.Add(student);
        await _db.SaveChangesAsync(cancellationToken);

        return ServiceResult<Student>.Ok(student);
    }

    public async Task<ServiceResult<Student>> UpdateAsync(int id, StudentFormViewModel model, CancellationToken cancellationToken = default)
    {
        var student = await _db.Students.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (student is null)
        {
            return ServiceResult<Student>.Fail("Student not found.");
        }

        var name = (model.Name ?? string.Empty).Trim();
        var roll = (model.RollNumber ?? string.Empty).Trim().ToUpperInvariant();
        var branch = (model.Branch ?? string.Empty).Trim();
        var email = string.IsNullOrWhiteSpace(model.Email) ? null : model.Email.Trim();

        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(roll) || string.IsNullOrWhiteSpace(branch))
        {
            return ServiceResult<Student>.Fail("Student name, roll number, and branch are required.");
        }

        var duplicate = await _db.Students.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id != id && s.RollNumber.ToUpper() == roll, cancellationToken);

        if (duplicate is not null)
        {
            return ServiceResult<Student>.Fail(
                $"Roll number '{roll}' is already registered (assigned to {duplicate.Name}).");
        }

        student.Name = name;
        student.RollNumber = roll;
        student.Branch = branch;
        student.Email = email;
        student.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);
        return ServiceResult<Student>.Ok(student);
    }
}
