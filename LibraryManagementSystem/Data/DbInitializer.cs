using LibraryManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Data;

public static class DbInitializer
{
    public static async Task SeedSampleCatalogAsync(LibraryDbContext context, CancellationToken cancellationToken = default)
    {
        var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        if (!await context.Books.AnyAsync(cancellationToken))
        {
            var sampleBooks = new List<Book>
            {
                new() { BookCode = "B001", Title = "Python Programming", Author = "Guido van Rossum", Category = "Technology", Isbn = "978-0-13-407643-0", Publisher = "Python Software Press", PublicationYear = 2021, TotalCopies = 3, AvailableCopies = 3, CreatedAtUtc = now, UpdatedAtUtc = now },
                new() { BookCode = "B002", Title = "Data Structures & Algorithms", Author = "Thomas H. Cormen", Category = "Computer Science", Isbn = "978-0-262-04630-5", Publisher = "MIT Press", PublicationYear = 2022, TotalCopies = 2, AvailableCopies = 2, CreatedAtUtc = now, UpdatedAtUtc = now },
                new() { BookCode = "B003", Title = "Clean Code", Author = "Robert C. Martin", Category = "Technology", Isbn = "978-0-13-235088-4", Publisher = "Prentice Hall", PublicationYear = 2008, TotalCopies = 2, AvailableCopies = 2, CreatedAtUtc = now, UpdatedAtUtc = now },
                new() { BookCode = "B004", Title = "The Great Gatsby", Author = "F. Scott Fitzgerald", Category = "Fiction", Isbn = "978-0-7432-7356-5", Publisher = "Scribner", PublicationYear = 1925, TotalCopies = 4, AvailableCopies = 4, CreatedAtUtc = now, UpdatedAtUtc = now },
                new() { BookCode = "B005", Title = "To Kill a Mockingbird", Author = "Harper Lee", Category = "Fiction", Isbn = "978-0-06-112008-4", Publisher = "Harper Perennial", PublicationYear = 1960, TotalCopies = 3, AvailableCopies = 3, CreatedAtUtc = now, UpdatedAtUtc = now },
                new() { BookCode = "B006", Title = "A Brief History of Time", Author = "Stephen Hawking", Category = "Science", Isbn = "978-0-553-38016-3", Publisher = "Bantam", PublicationYear = 1988, TotalCopies = 2, AvailableCopies = 2, CreatedAtUtc = now, UpdatedAtUtc = now },
                new() { BookCode = "B007", Title = "Sapiens", Author = "Yuval Noah Harari", Category = "History", Isbn = "978-0-06-231609-7", Publisher = "Harper", PublicationYear = 2015, TotalCopies = 3, AvailableCopies = 3, CreatedAtUtc = now, UpdatedAtUtc = now },
                new() { BookCode = "B008", Title = "Database Management", Author = "Ramez Elmasri", Category = "Computer Science", Isbn = "978-0-13-397077-7", Publisher = "Pearson", PublicationYear = 2016, TotalCopies = 2, AvailableCopies = 2, CreatedAtUtc = now, UpdatedAtUtc = now },
                new() { BookCode = "B009", Title = "Operating Systems", Author = "Abraham Silberschatz", Category = "Computer Science", Isbn = "978-1-119-80036-1", Publisher = "Wiley", PublicationYear = 2018, TotalCopies = 2, AvailableCopies = 2, CreatedAtUtc = now, UpdatedAtUtc = now },
                new() { BookCode = "B010", Title = "Introduction to AI", Author = "Stuart Russell", Category = "Technology", Isbn = "978-0-13-461099-3", Publisher = "Pearson", PublicationYear = 2020, TotalCopies = 1, AvailableCopies = 1, CreatedAtUtc = now, UpdatedAtUtc = now }
            };

            await context.Books.AddRangeAsync(sampleBooks, cancellationToken);
        }

        if (!await context.Students.AnyAsync(cancellationToken))
        {
            var sampleStudents = new List<Student>
            {
                new() { StudentCode = "S001", Name = "Aarav Sharma", RollNumber = "CS2024001", Branch = "Computer Science", Email = "aarav.sharma@library.edu", CreatedAtUtc = now, UpdatedAtUtc = now },
                new() { StudentCode = "S002", Name = "Priya Patel", RollNumber = "CS2024002", Branch = "Computer Science", Email = "priya.patel@library.edu", CreatedAtUtc = now, UpdatedAtUtc = now },
                new() { StudentCode = "S003", Name = "Rohit Verma", RollNumber = "EC2024003", Branch = "Electronics", Email = "rohit.verma@library.edu", CreatedAtUtc = now, UpdatedAtUtc = now },
                new() { StudentCode = "S004", Name = "Sneha Nair", RollNumber = "ME2024004", Branch = "Mechanical", Email = "sneha.nair@library.edu", CreatedAtUtc = now, UpdatedAtUtc = now },
                new() { StudentCode = "S005", Name = "Arjun Kumar", RollNumber = "CS2024005", Branch = "Computer Science", Email = "arjun.kumar@library.edu", CreatedAtUtc = now, UpdatedAtUtc = now },
                new() { StudentCode = "S006", Name = "Divya Reddy", RollNumber = "IT2024006", Branch = "Information Technology", Email = "divya.reddy@library.edu", CreatedAtUtc = now, UpdatedAtUtc = now },
                new() { StudentCode = "S007", Name = "Kabir Singh", RollNumber = "EC2024007", Branch = "Electronics", Email = "kabir.singh@library.edu", CreatedAtUtc = now, UpdatedAtUtc = now },
                new() { StudentCode = "S008", Name = "Meera Iyer", RollNumber = "CS2024008", Branch = "Computer Science", Email = "meera.iyer@library.edu", CreatedAtUtc = now, UpdatedAtUtc = now }
            };

            await context.Students.AddRangeAsync(sampleStudents, cancellationToken);
        }

        if (context.ChangeTracker.HasChanges())
        {
            await context.SaveChangesAsync(cancellationToken);
        }
    }
}
