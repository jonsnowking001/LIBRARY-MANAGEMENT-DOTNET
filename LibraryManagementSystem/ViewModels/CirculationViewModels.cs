using System.ComponentModel.DataAnnotations;
using LibraryManagementSystem.Models;

namespace LibraryManagementSystem.ViewModels;

public class IssueBookViewModel
{
    [Required(ErrorMessage = "Please select a student.")]
    [Display(Name = "Student")]
    public string StudentCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please select a book.")]
    [Display(Name = "Book")]
    public string BookCode { get; set; } = string.Empty;

    public int LoanPeriodDays { get; set; } = 14;
    public int MaxBorrowLimit { get; set; } = 3;
    public decimal FinePerDay { get; set; } = 5.00m;

    public IReadOnlyList<StudentCardViewModel> EligibleStudents { get; set; } = Array.Empty<StudentCardViewModel>();
    public IReadOnlyList<Book> AvailableBooks { get; set; } = Array.Empty<Book>();
}

public class ReturnBookViewModel
{
    [Required(ErrorMessage = "Student ID is required.")]
    [Display(Name = "Student ID")]
    public string StudentCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Book ID is required.")]
    [Display(Name = "Book ID")]
    public string BookCode { get; set; } = string.Empty;

    public IReadOnlyList<ActiveBorrowItemViewModel> ActiveRecords { get; set; } = Array.Empty<ActiveBorrowItemViewModel>();
}

public class ActiveBorrowItemViewModel
{
    public string RecordCode { get; set; } = string.Empty;
    public string StudentCode { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public string BookCode { get; set; } = string.Empty;
    public string BookTitle { get; set; } = string.Empty;
    public DateOnly IssueDate { get; set; }
    public DateOnly DueDate { get; set; }
    public int DaysUntilDue { get; set; }
    public decimal EstimatedFine { get; set; }
}
