using System.ComponentModel.DataAnnotations;

namespace ClubEventWeb.Models;

public sealed class LoginViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}

public sealed class InitialAdminViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required, StringLength(100, MinimumLength = 12), DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), Compare(nameof(Password))]
    public string ConfirmPassword { get; set; } = string.Empty;

    [Required, DataType(DataType.Password)]
    public string SetupKey { get; set; } = string.Empty;
}

public sealed class CreateStaffViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required, StringLength(100, MinimumLength = 12), DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), Compare(nameof(Password))]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public sealed class StaffListViewModel
{
    public IReadOnlyList<Microsoft.AspNetCore.Identity.IdentityUser> Users { get; init; } = [];
    public CreateStaffViewModel NewStaff { get; init; } = new();
}

public sealed class CreateStudentViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;
}

public sealed class StudentListViewModel
{
    public IReadOnlyList<Microsoft.AspNetCore.Identity.IdentityUser> Users { get; init; } = [];
    public CreateStudentViewModel NewStudent { get; init; } = new();
}

public sealed class EditStudentViewModel
{
    [Required]
    public string UserId { get; set; } = string.Empty;

    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;
}

public sealed class ChangeInitialPasswordViewModel
{
    [Required, DataType(DataType.Password)]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required, StringLength(100, MinimumLength = 12), DataType(DataType.Password)]
    public string NewPassword { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), Compare(nameof(NewPassword))]
    public string ConfirmPassword { get; set; } = string.Empty;
}
