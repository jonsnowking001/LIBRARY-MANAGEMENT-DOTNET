using System.ComponentModel.DataAnnotations;

namespace LibraryManagementSystem.ViewModels;

public class LoginViewModel
{
    [Required(ErrorMessage = "Username is required.")]
    [MaxLength(80)]
    [Display(Name = "Username")]
    public string Username { get; set; } = string.Empty;

    [Required(ErrorMessage = "Password is required.")]
    [DataType(DataType.Password)]
    [Display(Name = "Password")]
    public string Password { get; set; } = string.Empty;

    public string? ReturnUrl { get; set; }
}

public class SetupAdminViewModel
{
    [Required(ErrorMessage = "Username is required.")]
    [StringLength(80, MinimumLength = 3, ErrorMessage = "Username must be between 3 and 80 characters.")]
    [Display(Name = "Administrator Username")]
    public string Username { get; set; } = string.Empty;

    [MaxLength(120)]
    [Display(Name = "Display Name")]
    public string? DisplayName { get; set; }

    [Required(ErrorMessage = "Password is required.")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters long.")]
    [DataType(DataType.Password)]
    [Display(Name = "Password")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please confirm your password.")]
    [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    [DataType(DataType.Password)]
    [Display(Name = "Confirm Password")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
