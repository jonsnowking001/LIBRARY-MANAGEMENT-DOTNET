using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LibraryManagementSystem.Models;

public class Book
{
    public int Id { get; set; }

    [Required]
    [MaxLength(16)]
    public string BookCode { get; set; } = string.Empty;

    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [MaxLength(200)]
    public string Author { get; set; } = string.Empty;

    [MaxLength(32)]
    public string? Isbn { get; set; }

    [Required]
    [MaxLength(100)]
    public string Category { get; set; } = string.Empty;

    [MaxLength(150)]
    public string? Publisher { get; set; }

    [Range(1450, 2100)]
    public int? PublicationYear { get; set; }

    [Range(1, 1000)]
    public int TotalCopies { get; set; } = 1;

    [Range(0, 1000)]
    public int AvailableCopies { get; set; } = 1;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<BorrowRecord> BorrowRecords { get; set; } = new List<BorrowRecord>();

    [NotMapped]
    public bool IsAvailable => AvailableCopies > 0;

    [NotMapped]
    public int IssuedCopies => TotalCopies - AvailableCopies;
}
