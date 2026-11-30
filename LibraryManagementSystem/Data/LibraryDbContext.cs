using LibraryManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Data;

public class LibraryDbContext : DbContext
{
    public LibraryDbContext(DbContextOptions<LibraryDbContext> options) : base(options)
    {
    }

    protected LibraryDbContext(DbContextOptions options) : base(options)
    {
    }

    public DbSet<AdminUser> AdminUsers => Set<AdminUser>();
    public DbSet<Book> Books => Set<Book>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<BorrowRecord> BorrowRecords => Set<BorrowRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AdminUser>(entity =>
        {
            entity.ToTable("Admins");
            entity.HasKey(a => a.Id);
            entity.HasIndex(a => a.Username).IsUnique();
            entity.Property(a => a.Username).IsRequired().HasMaxLength(80);
            entity.Property(a => a.PasswordHash).IsRequired().HasMaxLength(512);
            entity.Property(a => a.DisplayName).HasMaxLength(120);
        });

        modelBuilder.Entity<Book>(entity =>
        {
            entity.ToTable("Books", t =>
            {
                t.HasCheckConstraint("CK_Books_TotalCopies_Positive", "\"TotalCopies\" >= 1");
                t.HasCheckConstraint("CK_Books_AvailableCopies_Range", "\"AvailableCopies\" >= 0 AND \"AvailableCopies\" <= \"TotalCopies\"");
            });

            entity.HasKey(b => b.Id);
            entity.HasIndex(b => b.BookCode).IsUnique();
            entity.HasIndex(b => b.Isbn)
                .IsUnique()
                .HasFilter("\"Isbn\" IS NOT NULL AND \"Isbn\" <> ''");
            entity.HasIndex(b => b.Category);

            entity.Property(b => b.BookCode).IsRequired().HasMaxLength(16);
            entity.Property(b => b.Title).IsRequired().HasMaxLength(200);
            entity.Property(b => b.Author).IsRequired().HasMaxLength(200);
            entity.Property(b => b.Isbn).HasMaxLength(32);
            entity.Property(b => b.Category).IsRequired().HasMaxLength(100);
            entity.Property(b => b.Publisher).HasMaxLength(150);
        });

        modelBuilder.Entity<Student>(entity =>
        {
            entity.ToTable("Students");
            entity.HasKey(s => s.Id);
            entity.HasIndex(s => s.StudentCode).IsUnique();
            entity.HasIndex(s => s.RollNumber).IsUnique();

            entity.Property(s => s.StudentCode).IsRequired().HasMaxLength(16);
            entity.Property(s => s.Name).IsRequired().HasMaxLength(200);
            entity.Property(s => s.RollNumber).IsRequired().HasMaxLength(50);
            entity.Property(s => s.Branch).IsRequired().HasMaxLength(100);
            entity.Property(s => s.Email).HasMaxLength(200);
        });

        modelBuilder.Entity<BorrowRecord>(entity =>
        {
            entity.ToTable("BorrowRecords", t =>
            {
                t.HasCheckConstraint("CK_BorrowRecords_FineAmount_NonNegative", "\"FineAmount\" >= 0");
            });

            entity.HasKey(r => r.Id);
            entity.HasIndex(r => r.RecordCode).IsUnique();
            entity.HasIndex(r => new { r.StudentId, r.IsReturned });
            entity.HasIndex(r => new { r.BookId, r.IsReturned });
            entity.HasIndex(r => r.DueDate);

            entity.Property(r => r.RecordCode).IsRequired().HasMaxLength(16);
            entity.Property(r => r.FineAmount).HasPrecision(10, 2);

            entity.HasOne(r => r.Student)
                .WithMany(s => s.BorrowRecords)
                .HasForeignKey(r => r.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.Book)
                .WithMany(b => b.BorrowRecords)
                .HasForeignKey(r => r.BookId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
