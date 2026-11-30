using System.ComponentModel.DataAnnotations;
using LibraryManagementSystem.Models;

namespace LibraryManagementSystem.ViewModels;

public class BookListViewModel
{
    public IReadOnlyList<Book> Books { get; set; } = Array.Empty<Book>();
    public IReadOnlyList<string> Categories { get; set; } = Array.Empty<string>();
    public string Search { get; set; } = string.Empty;
    public string Filter { get; set; } = "all";
    public string Category { get; set; } = string.Empty;
}

public class BookFormViewModel
{
    public int? Id { get; set; }
    public string? BookCode { get; set; }

    [Required(ErrorMessage = "Book title is required.")]
    [MaxLength(200, ErrorMessage = "Book title cannot exceed 200 characters.")]
    [Display(Name = "Book Title")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Author name is required.")]
    [MaxLength(200, ErrorMessage = "Author name cannot exceed 200 characters.")]
    [Display(Name = "Author")]
    public string Author { get; set; } = string.Empty;

    [MaxLength(32, ErrorMessage = "ISBN cannot exceed 32 characters.")]
    [RegularExpression(@"^[0-9Xx\-\s]*$", ErrorMessage = "ISBN may only contain digits, hyphens, spaces, or X.")]
    [Display(Name = "ISBN")]
    public string? Isbn { get; set; }

    [Required(ErrorMessage = "Category / Genre is required.")]
    [MaxLength(100, ErrorMessage = "Category cannot exceed 100 characters.")]
    [Display(Name = "Category / Genre")]
    public string Category { get; set; } = string.Empty;

    [MaxLength(150, ErrorMessage = "Publisher cannot exceed 150 characters.")]
    [Display(Name = "Publisher")]
    public string? Publisher { get; set; }

    [Range(1450, 2100, ErrorMessage = "Publication year must be between 1450 and 2100.")]
    [Display(Name = "Publication Year")]
    public int? PublicationYear { get; set; }

    [Required(ErrorMessage = "Number of copies is required.")]
    [Range(1, 1000, ErrorMessage = "Number of copies must be between 1 and 1,000.")]
    [Display(Name = "Total Copies")]
    public int TotalCopies { get; set; } = 1;

    public int AvailableCopies { get; set; } = 1;
    public int IssuedCopies { get; set; }
}
