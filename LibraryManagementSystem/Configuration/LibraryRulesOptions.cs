namespace LibraryManagementSystem.Configuration;

public sealed class LibraryRulesOptions
{
    public const string SectionName = "LibraryRules";

    public int LoanPeriodDays { get; set; } = 14;
    public int MaxBorrowLimit { get; set; } = 3;
    public decimal FinePerDay { get; set; } = 5.00m;
}
