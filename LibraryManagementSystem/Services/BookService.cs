using LibraryManagementSystem.Data;
using LibraryManagementSystem.Models;
using LibraryManagementSystem.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Services;

public interface IBookService
{
    Task<BookListViewModel> GetCatalogAsync(string? search, string? filter, string? category, CancellationToken cancellationToken = default);
    Task<Book?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<ServiceResult<Book>> CreateAsync(BookFormViewModel model, CancellationToken cancellationToken = default);
    Task<ServiceResult<Book>> UpdateAsync(int id, BookFormViewModel model, CancellationToken cancellationToken = default);
    Task<ServiceResult<string>> DeleteAsync(int id, CancellationToken cancellationToken = default);
}

public sealed class BookService : IBookService
{
    private readonly LibraryDbContext _db;
    private readonly ILibraryIdGenerator _idGenerator;

    public BookService(LibraryDbContext db, ILibraryIdGenerator idGenerator)
    {
        _db = db;
        _idGenerator = idGenerator;
    }

    public async Task<BookListViewModel> GetCatalogAsync(
        string? search,
        string? filter,
        string? category,
        CancellationToken cancellationToken = default)
    {
        var trimmedSearch = (search ?? string.Empty).Trim();
        var normalizedFilter = string.IsNullOrWhiteSpace(filter) ? "all" : filter.Trim().ToLowerInvariant();
        var trimmedCategory = (category ?? string.Empty).Trim();

        var query = _db.Books.AsNoTracking().AsQueryable();

        if (!string.IsNullOrEmpty(trimmedSearch))
        {
            var term = trimmedSearch.ToLower();
            query = query.Where(b =>
                b.Title.ToLower().Contains(term) ||
                b.Author.ToLower().Contains(term) ||
                b.BookCode.ToLower().Contains(term) ||
                (b.Isbn != null && b.Isbn.ToLower().Contains(term)));
        }

        if (normalizedFilter == "available")
        {
            query = query.Where(b => b.AvailableCopies > 0);
        }
        else if (normalizedFilter == "issued")
        {
            query = query.Where(b => b.AvailableCopies < b.TotalCopies);
        }

        if (!string.IsNullOrEmpty(trimmedCategory))
        {
            query = query.Where(b => b.Category == trimmedCategory);
        }

        var books = await query.OrderBy(b => b.Id).ToListAsync(cancellationToken);
        var isUnfiltered = string.IsNullOrEmpty(trimmedSearch) &&
                           normalizedFilter == "all" &&
                           string.IsNullOrEmpty(trimmedCategory);

        var categories = isUnfiltered
            ? books.Select(b => b.Category).Distinct().OrderBy(c => c).ToList()
            : await _db.Books.AsNoTracking()
                .Select(b => b.Category)
                .Distinct()
                .OrderBy(c => c)
                .ToListAsync(cancellationToken);

        return new BookListViewModel
        {
            Books = books,
            Categories = categories,
            Search = trimmedSearch,
            Filter = normalizedFilter,
            Category = trimmedCategory
        };
    }

    public async Task<Book?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _db.Books.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
    }

    public async Task<ServiceResult<Book>> CreateAsync(BookFormViewModel model, CancellationToken cancellationToken = default)
    {
        var title = (model.Title ?? string.Empty).Trim();
        var author = (model.Author ?? string.Empty).Trim();
        var category = (model.Category ?? string.Empty).Trim();
        var isbn = NormalizeIsbn(model.Isbn);
        var publisher = string.IsNullOrWhiteSpace(model.Publisher) ? null : model.Publisher.Trim();

        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(author) || string.IsNullOrWhiteSpace(category))
        {
            return ServiceResult<Book>.Fail("Book title, author, and category are required.");
        }

        if (title.Length > 200 || author.Length > 200 || category.Length > 100)
        {
            return ServiceResult<Book>.Fail("One or more text fields exceed the maximum allowed length.");
        }

        if (model.TotalCopies <= 0 || model.TotalCopies > 1000)
        {
            return ServiceResult<Book>.Fail("Total copies must be between 1 and 1,000.");
        }

        if (isbn is not null)
        {
            var duplicateIsbn = await _db.Books.AsNoTracking()
                .AnyAsync(b => b.Isbn != null && b.Isbn.ToLower() == isbn.ToLower(), cancellationToken);
            if (duplicateIsbn)
            {
                return ServiceResult<Book>.Fail($"A book with ISBN '{isbn}' already exists.");
            }
        }

        var now = DateTime.UtcNow;
        var book = new Book
        {
            BookCode = await _idGenerator.NextBookCodeAsync(cancellationToken),
            Title = title,
            Author = author,
            Category = category,
            Isbn = isbn,
            Publisher = publisher,
            PublicationYear = model.PublicationYear,
            TotalCopies = model.TotalCopies,
            AvailableCopies = model.TotalCopies,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        _db.Books.Add(book);
        await _db.SaveChangesAsync(cancellationToken);

        return ServiceResult<Book>.Ok(book);
    }

    public async Task<ServiceResult<Book>> UpdateAsync(int id, BookFormViewModel model, CancellationToken cancellationToken = default)
    {
        var book = await _db.Books.FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
        if (book is null)
        {
            return ServiceResult<Book>.Fail("Book not found.");
        }

        var title = (model.Title ?? string.Empty).Trim();
        var author = (model.Author ?? string.Empty).Trim();
        var category = (model.Category ?? string.Empty).Trim();
        var isbn = NormalizeIsbn(model.Isbn);
        var publisher = string.IsNullOrWhiteSpace(model.Publisher) ? null : model.Publisher.Trim();

        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(author) || string.IsNullOrWhiteSpace(category))
        {
            return ServiceResult<Book>.Fail("Book title, author, and category are required.");
        }

        if (model.TotalCopies <= 0 || model.TotalCopies > 1000)
        {
            return ServiceResult<Book>.Fail("Total copies must be between 1 and 1,000.");
        }

        var activeIssuedCount = await _db.BorrowRecords.CountAsync(r => r.BookId == id && !r.IsReturned, cancellationToken);
        if (model.TotalCopies < activeIssuedCount)
        {
            return ServiceResult<Book>.Fail(
                $"Total copies cannot be less than the {activeIssuedCount} copy/copies currently issued.");
        }

        if (isbn is not null)
        {
            var duplicateIsbn = await _db.Books.AsNoTracking()
                .AnyAsync(b => b.Id != id && b.Isbn != null && b.Isbn.ToLower() == isbn.ToLower(), cancellationToken);
            if (duplicateIsbn)
            {
                return ServiceResult<Book>.Fail($"Another book with ISBN '{isbn}' already exists.");
            }
        }

        book.Title = title;
        book.Author = author;
        book.Category = category;
        book.Isbn = isbn;
        book.Publisher = publisher;
        book.PublicationYear = model.PublicationYear;
        book.TotalCopies = model.TotalCopies;
        book.AvailableCopies = model.TotalCopies - activeIssuedCount;
        book.UpdatedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);
        return ServiceResult<Book>.Ok(book);
    }

    public async Task<ServiceResult<string>> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var book = await _db.Books.FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
        if (book is null)
        {
            return ServiceResult<string>.Fail("Book not found.");
        }

        var activeBorrows = await _db.BorrowRecords.CountAsync(r => r.BookId == id && !r.IsReturned, cancellationToken);
        if (book.AvailableCopies < book.TotalCopies || activeBorrows > 0)
        {
            var issuedCount = Math.Max(book.TotalCopies - book.AvailableCopies, activeBorrows);
            return ServiceResult<string>.Fail(
                $"Cannot remove '{book.Title}' — {issuedCount} copy/copies currently issued.");
        }

        var hasAnyBorrowHistory = await _db.BorrowRecords.AnyAsync(r => r.BookId == id, cancellationToken);
        if (hasAnyBorrowHistory)
        {
            return ServiceResult<string>.Fail(
                $"Cannot remove '{book.Title}' because it has historical borrowing records.");
        }

        var title = book.Title;
        _db.Books.Remove(book);
        await _db.SaveChangesAsync(cancellationToken);

        return ServiceResult<string>.Ok(title);
    }

    private static string? NormalizeIsbn(string? isbn)
    {
        if (string.IsNullOrWhiteSpace(isbn))
        {
            return null;
        }
        return isbn.Trim().ToUpperInvariant();
    }
}
