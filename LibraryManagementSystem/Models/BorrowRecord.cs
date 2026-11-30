using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LibraryManagementSystem.Models;

public class BorrowRecord
{
    public int Id { get; set; }

    [Required]
    [MaxLength(16)]
    public string RecordCode { get; set; } = string.Empty;

    public int StudentId { get; set; }
    public Student Student { get; set; } = null!;

    public int BookId { get; set; }
    public Book Book { get; set; } = null!;

    public DateOnly IssueDate { get; set; }

    public DateOnly DueDate { get; set; }

    public DateOnly? ReturnDate { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal FineAmount { get; set; }

    public bool IsReturned { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
