using LibraryManagementSystem.Data;
using LibraryManagementSystem.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagementSystem.Services;

public interface IAdminAuthService
{
    Task<bool> HasAnyAdminAsync(CancellationToken cancellationToken = default);
    Task<AdminUser?> AuthenticateAsync(string username, string password, CancellationToken cancellationToken = default);
    Task<ServiceResult<AdminUser>> CreateAdminAsync(string username, string password, string? displayName = null, CancellationToken cancellationToken = default);
}

public sealed class AdminAuthService : IAdminAuthService
{
    private readonly LibraryDbContext _db;
    private readonly IPasswordHasher<AdminUser> _passwordHasher;

    public AdminAuthService(LibraryDbContext db, IPasswordHasher<AdminUser> passwordHasher)
    {
        _db = db;
        _passwordHasher = passwordHasher;
    }

    public async Task<bool> HasAnyAdminAsync(CancellationToken cancellationToken = default)
    {
        return await _db.AdminUsers.AsNoTracking().AnyAsync(cancellationToken);
    }

    public async Task<AdminUser?> AuthenticateAsync(string username, string password, CancellationToken cancellationToken = default)
    {
        var normalizedUsername = (username ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(normalizedUsername) || string.IsNullOrEmpty(password))
        {
            return null;
        }

        var admin = await _db.AdminUsers
            .FirstOrDefaultAsync(a => a.Username.ToLower() == normalizedUsername.ToLower(), cancellationToken);

        if (admin is null)
        {
            return null;
        }

        var verification = _passwordHasher.VerifyHashedPassword(admin, admin.PasswordHash, password);
        if (verification == PasswordVerificationResult.Failed)
        {
            return null;
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            admin.PasswordHash = _passwordHasher.HashPassword(admin, password);
        }

        admin.LastLoginAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return admin;
    }

    public async Task<ServiceResult<AdminUser>> CreateAdminAsync(
        string username,
        string password,
        string? displayName = null,
        CancellationToken cancellationToken = default)
    {
        var trimmedUsername = (username ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmedUsername) || trimmedUsername.Length < 3)
        {
            return ServiceResult<AdminUser>.Fail("Username must be at least 3 characters long.");
        }

        if (trimmedUsername.Length > 80)
        {
            return ServiceResult<AdminUser>.Fail("Username cannot exceed 80 characters.");
        }

        if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
        {
            return ServiceResult<AdminUser>.Fail("Password must be at least 8 characters long.");
        }

        var exists = await _db.AdminUsers
            .AnyAsync(a => a.Username.ToLower() == trimmedUsername.ToLower(), cancellationToken);

        if (exists)
        {
            return ServiceResult<AdminUser>.Fail($"Administrator '{trimmedUsername}' already exists.");
        }

        var admin = new AdminUser
        {
            Username = trimmedUsername,
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? trimmedUsername : displayName.Trim(),
            CreatedAtUtc = DateTime.UtcNow
        };
        admin.PasswordHash = _passwordHasher.HashPassword(admin, password);

        _db.AdminUsers.Add(admin);
        await _db.SaveChangesAsync(cancellationToken);

        return ServiceResult<AdminUser>.Ok(admin);
    }
}
