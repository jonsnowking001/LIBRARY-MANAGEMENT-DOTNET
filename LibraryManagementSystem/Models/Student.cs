using System.ComponentModel.DataAnnotations;

namespace LibraryManagementSystem.Models;

public class Student
{
    public int Id { get; set; }

    [Required]
    [MaxLength(16)]
    public string StudentCode { get; set; } = string.Empty;

    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [MaxLength(50)]
    public string RollNumber { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string Branch { get; set; } = string.Empty;

    [EmailAddress]
    [MaxLength(200)]
    public string? Email { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<BorrowRecord> BorrowRecords { get; set; } = new List<BorrowRecord>();
}
