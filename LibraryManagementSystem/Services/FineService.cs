using LibraryManagementSystem.Configuration;
using Microsoft.Extensions.Options;

namespace LibraryManagementSystem.Services;

public interface IFineService
{
    decimal FinePerDay { get; }
    int LoanPeriodDays { get; }
    int MaxBorrowLimit { get; }

    int CalculateOverdueDays(DateOnly dueDate, DateOnly asOfDate);
    int DaysUntilDue(DateOnly dueDate, DateOnly asOfDate);
    decimal EstimateFine(DateOnly dueDate, DateOnly asOfDate);
    decimal CalculateFinalizedFine(DateOnly dueDate, DateOnly returnDate);
}

public sealed class FineService : IFineService
{
    private readonly LibraryRulesOptions _rules;

    public FineService(IOptions<LibraryRulesOptions> options)
    {
        _rules = options.Value;
    }

    public decimal FinePerDay => _rules.FinePerDay;
    public int LoanPeriodDays => _rules.LoanPeriodDays;
    public int MaxBorrowLimit => _rules.MaxBorrowLimit;

    public int CalculateOverdueDays(DateOnly dueDate, DateOnly asOfDate)
    {
        var diff = asOfDate.DayNumber - dueDate.DayNumber;
        return Math.Max(0, diff);
    }

    public int DaysUntilDue(DateOnly dueDate, DateOnly asOfDate)
    {
        return dueDate.DayNumber - asOfDate.DayNumber;
    }

    /// <summary>
    /// Pure read-only calculation of estimated overdue fine as of a reference date.
    /// Does not mutate database records.
    /// </summary>
    public decimal EstimateFine(DateOnly dueDate, DateOnly asOfDate)
    {
        var overdueDays = CalculateOverdueDays(dueDate, asOfDate);
        return overdueDays * _rules.FinePerDay;
    }

    /// <summary>
    /// Computes the finalized fine assessed when a book is returned.
    /// </summary>
    public decimal CalculateFinalizedFine(DateOnly dueDate, DateOnly returnDate)
    {
        var overdueDays = CalculateOverdueDays(dueDate, returnDate);
        return overdueDays * _rules.FinePerDay;
    }
}
