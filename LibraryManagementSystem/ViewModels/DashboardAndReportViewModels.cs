namespace LibraryManagementSystem.ViewModels;

public class LibraryStatsViewModel
{
    public int TotalBookTitles { get; set; }
    public int TotalCopies { get; set; }
    public int AvailableCopies { get; set; }
    public int IssuedCopies { get; set; }
    public int TotalStudents { get; set; }
    public int ActiveBorrows { get; set; }
    public int OverdueBooks { get; set; }
    public int TotalTransactions { get; set; }
    public int ReturnedTransactions { get; set; }
    public decimal TotalFinesAssessed { get; set; }
    public decimal EstimatedAccruedFines { get; set; }
}

public class RecentTransactionViewModel
{
    public string RecordCode { get; set; } = string.Empty;
    public int StudentId { get; set; }
    public string StudentCode { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public string BookCode { get; set; } = string.Empty;
    public string BookTitle { get; set; } = string.Empty;
    public DateOnly IssueDate { get; set; }
    public DateOnly DueDate { get; set; }
    public DateOnly? ReturnDate { get; set; }
    public bool IsReturned { get; set; }
    public int DaysUntilDue { get; set; }
    public decimal FineAmount { get; set; }
}

public class DashboardViewModel
{
    public LibraryStatsViewModel Stats { get; set; } = new();
    public IReadOnlyList<RecentTransactionViewModel> RecentTransactions { get; set; } = Array.Empty<RecentTransactionViewModel>();
}

public class DistributionItemViewModel
{
    public string Label { get; set; } = string.Empty;
    public int Count { get; set; }
    public int Percentage { get; set; }
}

public class OverdueReportItemViewModel
{
    public string RecordCode { get; set; } = string.Empty;
    public int StudentId { get; set; }
    public string StudentCode { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public string BookCode { get; set; } = string.Empty;
    public string BookTitle { get; set; } = string.Empty;
    public DateOnly IssueDate { get; set; }
    public DateOnly DueDate { get; set; }
    public int OverdueDays { get; set; }
    public decimal EstimatedFine { get; set; }
}

public class BookAvailabilityItemViewModel
{
    public int Id { get; set; }
    public string BookCode { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public int TotalCopies { get; set; }
    public int AvailableCopies { get; set; }
    public int IssuedCopies { get; set; }
}

public class ReportsViewModel
{
    public LibraryStatsViewModel Stats { get; set; } = new();
    public IReadOnlyList<DistributionItemViewModel> CategoryDistribution { get; set; } = Array.Empty<DistributionItemViewModel>();
    public IReadOnlyList<DistributionItemViewModel> BranchDistribution { get; set; } = Array.Empty<DistributionItemViewModel>();
    public IReadOnlyList<OverdueReportItemViewModel> OverdueRecords { get; set; } = Array.Empty<OverdueReportItemViewModel>();
    public IReadOnlyList<ActiveBorrowItemViewModel> IssuedRecords { get; set; } = Array.Empty<ActiveBorrowItemViewModel>();
    public IReadOnlyList<RecentTransactionViewModel> ReturnedRecords { get; set; } = Array.Empty<RecentTransactionViewModel>();
    public IReadOnlyList<BookAvailabilityItemViewModel> BookAvailability { get; set; } = Array.Empty<BookAvailabilityItemViewModel>();
}
