using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace ClubEventWeb.Models;

public sealed class ProfileDirectoryViewModel
{
    public IReadOnlyList<ProfileCardViewModel> Members { get; init; } = [];
}

public sealed class ProfileCardViewModel
{
    public string UserId { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string Role { get; init; } = string.Empty;
    public string? Bio { get; init; }
    public string? AvatarUrl { get; init; }
    public bool CanEdit { get; init; }
}

public sealed class EditProfileViewModel
{
    [Required, StringLength(80)]
    public string DisplayName { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Bio { get; set; }

    public IFormFile? Avatar { get; set; }

    public bool RemoveAvatar { get; set; }

    public string UserId { get; set; } = string.Empty;

    public string Role { get; set; } = string.Empty;

    public string? ExistingAvatarUrl { get; set; }
}
