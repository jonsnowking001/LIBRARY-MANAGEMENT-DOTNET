using System.Text.RegularExpressions;
using LibraryManagementSystem.Data;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Services;

public interface ILibraryIdGenerator
{
    Task<string> NextBookCodeAsync(CancellationToken cancellationToken = default);
    Task<string> NextStudentCodeAsync(CancellationToken cancellationToken = default);
    Task<string> NextRecordCodeAsync(CancellationToken cancellationToken = default);
}

public sealed partial class LibraryIdGenerator : ILibraryIdGenerator
{
    private readonly LibraryDbContext _db;

    public LibraryIdGenerator(LibraryDbContext db)
    {
        _db = db;
    }

    public async Task<string> NextBookCodeAsync(CancellationToken cancellationToken = default)
    {
        var codes = await _db.Books.AsNoTracking().Select(b => b.BookCode).ToListAsync(cancellationToken);
        var maxId = await _db.Books.AsNoTracking().Select(b => (int?)b.Id).MaxAsync(cancellationToken) ?? 0;
        var num = Math.Max(GetMaxNumericSuffix(codes), maxId) + 1;

        while (codes.Contains($"B{num:D3}", StringComparer.OrdinalIgnoreCase))
        {
            num++;
        }

        return $"B{num:D3}";
    }

    public async Task<string> NextStudentCodeAsync(CancellationToken cancellationToken = default)
    {
        var codes = await _db.Students.AsNoTracking().Select(s => s.StudentCode).ToListAsync(cancellationToken);
        var maxId = await _db.Students.AsNoTracking().Select(s => (int?)s.Id).MaxAsync(cancellationToken) ?? 0;
        var num = Math.Max(GetMaxNumericSuffix(codes), maxId) + 1;

        while (codes.Contains($"S{num:D3}", StringComparer.OrdinalIgnoreCase))
        {
            num++;
        }

        return $"S{num:D3}";
    }

    public async Task<string> NextRecordCodeAsync(CancellationToken cancellationToken = default)
    {
        var codes = await _db.BorrowRecords.AsNoTracking().Select(r => r.RecordCode).ToListAsync(cancellationToken);
        var maxId = await _db.BorrowRecords.AsNoTracking().Select(r => (int?)r.Id).MaxAsync(cancellationToken) ?? 0;
        var num = Math.Max(GetMaxNumericSuffix(codes), maxId) + 1;

        while (codes.Contains($"R{num:D4}", StringComparer.OrdinalIgnoreCase))
        {
            num++;
        }

        return $"R{num:D4}";
    }

    private static int GetMaxNumericSuffix(IEnumerable<string> codes)
    {
        var max = 0;
        foreach (var code in codes)
        {
            if (string.IsNullOrWhiteSpace(code)) continue;
            var match = TrailingDigitsRegex().Match(code);
            if (match.Success && int.TryParse(match.Groups[1].Value, out var value))
            {
                if (value > max) max = value;
            }
        }
        return max;
    }

    [GeneratedRegex(@"(\d+)$")]
    private static partial Regex TrailingDigitsRegex();
}
