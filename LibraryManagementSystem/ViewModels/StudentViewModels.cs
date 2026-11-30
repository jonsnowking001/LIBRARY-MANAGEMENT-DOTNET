using System.ComponentModel.DataAnnotations;

namespace LibraryManagementSystem.ViewModels;

public class StudentListViewModel
{
    public IReadOnlyList<StudentCardViewModel> Students { get; set; } = Array.Empty<StudentCardViewModel>();
    public string Search { get; set; } = string.Empty;
    public int MaxBorrowLimit { get; set; } = 3;
}

public class StudentCardViewModel
{
    public int Id { get; set; }
    public string StudentCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string RollNumber { get; set; } = string.Empty;
    public string Branch { get; set; } = string.Empty;
    public string? Email { get; set; }
    public int ActiveBorrowCount { get; set; }
    public int MaxBorrowLimit { get; set; } = 3;
}

public class StudentFormViewModel
{
    public int? Id { get; set; }
    public string? StudentCode { get; set; }

    [Required(ErrorMessage = "Student name is required.")]
    [MaxLength(200, ErrorMessage = "Student name cannot exceed 200 characters.")]
    [Display(Name = "Student Name")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Roll number is required.")]
    [MaxLength(50, ErrorMessage = "Roll number cannot exceed 50 characters.")]
    [Display(Name = "Roll Number")]
    public string RollNumber { get; set; } = string.Empty;

    [Required(ErrorMessage = "Branch / Department is required.")]
    [MaxLength(100, ErrorMessage = "Branch cannot exceed 100 characters.")]
    [Display(Name = "Branch")]
    public string Branch { get; set; } = string.Empty;

    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    [MaxLength(200, ErrorMessage = "Email cannot exceed 200 characters.")]
    [Display(Name = "Email (Optional)")]
    public string? Email { get; set; }
}

public class StudentDetailViewModel
{
    public int Id { get; set; }
    public string StudentCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string RollNumber { get; set; } = string.Empty;
    public string Branch { get; set; } = string.Empty;
    public string? Email { get; set; }
    public int ActiveBorrowCount { get; set; }
    public int MaxBorrowLimit { get; set; } = 3;
    public decimal TotalFinesAssessed { get; set; }
    public IReadOnlyList<StudentBorrowHistoryItemViewModel> CurrentlyIssued { get; set; } = Array.Empty<StudentBorrowHistoryItemViewModel>();
    public IReadOnlyList<StudentBorrowHistoryItemViewModel> History { get; set; } = Array.Empty<StudentBorrowHistoryItemViewModel>();
}

public class StudentBorrowHistoryItemViewModel
{
    public string RecordCode { get; set; } = string.Empty;
    public string BookCode { get; set; } = string.Empty;
    public string BookTitle { get; set; } = string.Empty;
    public DateOnly IssueDate { get; set; }
    public DateOnly DueDate { get; set; }
    public DateOnly? ReturnDate { get; set; }
    public bool IsReturned { get; set; }
    public decimal FinalizedFine { get; set; }
    public decimal EstimatedFine { get; set; }
    public int DaysUntilDue { get; set; }
}
