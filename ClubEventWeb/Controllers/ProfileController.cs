using System.Security.Claims;
using ClubEventWeb.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

public sealed class ProfileController : Controller
{
    private const long MaximumAvatarSize = 2 * 1024 * 1024;
    private readonly UserManager<IdentityUser> _userManager;
    private readonly AuthDbContext _authContext;
    private readonly IWebHostEnvironment _environment;

    public ProfileController(UserManager<IdentityUser> userManager, AuthDbContext authContext, IWebHostEnvironment environment)
    {
        _userManager = userManager;
        _authContext = authContext;
        _environment = environment;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var users = await GetCommunityMembersAsync();
        var members = await CreateProfileCardsAsync(users);
        return View(new ProfileDirectoryViewModel { Members = members });
    }

    [HttpGet]
    public async Task<IActionResult> Details(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user == null || !await HasCommunityRoleAsync(user))
        {
            return NotFound();
        }

        return View(await CreateProfileCardAsync(user));
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Edit(string? id = null)
    {
        var user = await GetEditableUserAsync(id);
        if (user == null)
        {
            return NotFound();
        }
        if (!CanEdit(user))
        {
            return Forbid();
        }

        var claims = await _userManager.GetClaimsAsync(user);
        return View(new EditProfileViewModel
        {
            UserId = user.Id,
            DisplayName = GetClaimValue(claims, ProfileClaims.DisplayName) ?? string.Empty,
            Bio = GetClaimValue(claims, ProfileClaims.Bio),
            ExistingAvatarUrl = GetClaimValue(claims, ProfileClaims.Avatar),
            Role = await GetPrimaryRoleAsync(user)
        });
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(MaximumAvatarSize + 128 * 1024)]
    public async Task<IActionResult> Edit(EditProfileViewModel model)
    {
        var user = await GetEditableUserAsync(model.UserId);
        if (user == null)
        {
            return NotFound();
        }
        if (!CanEdit(user))
        {
            return Forbid();
        }

        model.DisplayName = model.DisplayName?.Trim() ?? string.Empty;
        model.Bio = string.IsNullOrWhiteSpace(model.Bio) ? null : model.Bio.Trim();
        if (string.IsNullOrWhiteSpace(model.DisplayName))
        {
            ModelState.AddModelError(nameof(model.DisplayName), "Vui lòng nhập tên hiển thị. / Please enter a display name.");
        }
        if (model.Avatar is { Length: > MaximumAvatarSize })
        {
            ModelState.AddModelError(nameof(model.Avatar), "Ảnh đại diện tối đa 2 MB. / Avatar must be 2 MB or smaller.");
        }

        string? avatarExtension = null;
        if (ModelState.IsValid && model.Avatar is { Length: > 0 })
        {
            avatarExtension = await GetImageExtensionAsync(model.Avatar);
            if (avatarExtension == null)
            {
                ModelState.AddModelError(nameof(model.Avatar), "Chỉ chấp nhận ảnh JPG, PNG hoặc WebP hợp lệ. / Upload a valid JPG, PNG, or WebP image.");
            }
        }

        var claims = await _userManager.GetClaimsAsync(user);
        model.Role = await GetPrimaryRoleAsync(user);
        model.ExistingAvatarUrl = GetClaimValue(claims, ProfileClaims.Avatar);
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var oldAvatarUrl = GetClaimValue(claims, ProfileClaims.Avatar);
        var newAvatarUrl = oldAvatarUrl;
        if (model.RemoveAvatar)
        {
            newAvatarUrl = null;
        }
        if (model.Avatar is { Length: > 0 } avatar && avatarExtension != null)
        {
            newAvatarUrl = await SaveAvatarAsync(avatar, avatarExtension);
        }

        var avatarWasSaved = !string.Equals(oldAvatarUrl, newAvatarUrl, StringComparison.Ordinal) && newAvatarUrl != null;
        var claimsCommitted = false;
        try
        {
            await using var transaction = await _authContext.Database.BeginTransactionAsync();
            var results = new[]
            {
                await SetUserClaimAsync(user, claims, ProfileClaims.DisplayName, model.DisplayName),
                await SetUserClaimAsync(user, claims, ProfileClaims.Bio, model.Bio),
                await SetUserClaimAsync(user, claims, ProfileClaims.Avatar, newAvatarUrl)
            };
            var errors = results.Where(result => !result.Succeeded).SelectMany(result => result.Errors).ToArray();
            if (errors.Length > 0)
            {
                await transaction.RollbackAsync();
                foreach (var error in errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
                model.ExistingAvatarUrl = oldAvatarUrl;
                return View(model);
            }

            await transaction.CommitAsync();
            claimsCommitted = true;
        }
        finally
        {
            if (!claimsCommitted && avatarWasSaved)
            {
                DeleteStoredAvatar(newAvatarUrl);
            }
        }

        if (!string.Equals(oldAvatarUrl, newAvatarUrl, StringComparison.Ordinal))
        {
            DeleteStoredAvatar(oldAvatarUrl);
        }

        return RedirectToAction(nameof(Details), new { id = user.Id });
    }

    private async Task<List<IdentityUser>> GetCommunityMembersAsync()
    {
        var members = new List<IdentityUser>();
        members.AddRange(await _userManager.GetUsersInRoleAsync(AppRoles.Admin));
        members.AddRange(await _userManager.GetUsersInRoleAsync(AppRoles.CheckIn));
        members.AddRange(await _userManager.GetUsersInRoleAsync(AppRoles.Student));
        return members.DistinctBy(user => user.Id).OrderBy(user => user.Email).ToList();
    }

    private async Task<bool> HasCommunityRoleAsync(IdentityUser user)
    {
        return await _userManager.IsInRoleAsync(user, AppRoles.Admin)
            || await _userManager.IsInRoleAsync(user, AppRoles.CheckIn)
            || await _userManager.IsInRoleAsync(user, AppRoles.Student);
    }

    private async Task<ProfileCardViewModel> CreateProfileCardAsync(IdentityUser user)
    {
        var claims = await _userManager.GetClaimsAsync(user);
        return new ProfileCardViewModel
        {
            UserId = user.Id,
            DisplayName = GetClaimValue(claims, ProfileClaims.DisplayName) ?? "Chưa cập nhật tên",
            Role = await GetPrimaryRoleAsync(user),
            Bio = GetClaimValue(claims, ProfileClaims.Bio),
            AvatarUrl = GetClaimValue(claims, ProfileClaims.Avatar),
            CanEdit = CanEdit(user)
        };
    }

    private async Task<List<ProfileCardViewModel>> CreateProfileCardsAsync(IReadOnlyCollection<IdentityUser> users)
    {
        if (users.Count == 0)
        {
            return [];
        }

        var userIds = users.Select(user => user.Id).ToArray();
        var claims = await _authContext.UserClaims.AsNoTracking()
            .Where(claim => userIds.Contains(claim.UserId)
                && (claim.ClaimType == ProfileClaims.DisplayName || claim.ClaimType == ProfileClaims.Bio || claim.ClaimType == ProfileClaims.Avatar))
            .ToListAsync();
        var claimsByUser = claims.GroupBy(claim => claim.UserId)
            .ToDictionary(group => group.Key, group => group.ToDictionary(claim => claim.ClaimType!, claim => claim.ClaimValue));
        var roles = await (from userRole in _authContext.UserRoles.AsNoTracking()
                           join role in _authContext.Roles.AsNoTracking() on userRole.RoleId equals role.Id
                           where userIds.Contains(userRole.UserId)
                           select new { userRole.UserId, role.Name })
            .ToListAsync();
        var rolesByUser = roles.GroupBy(role => role.UserId)
            .ToDictionary(group => group.Key, group => group.Select(role => role.Name).ToHashSet(StringComparer.Ordinal));

        var cards = new List<ProfileCardViewModel>(users.Count);
        foreach (var user in users)
        {
            var profileClaims = claimsByUser.GetValueOrDefault(user.Id);
            var userRoles = rolesByUser.GetValueOrDefault(user.Id);
            var primaryRole = userRoles?.Contains(AppRoles.Admin) == true ? AppRoles.Admin
                : userRoles?.Contains(AppRoles.CheckIn) == true ? AppRoles.CheckIn
                : AppRoles.Student;
            cards.Add(new ProfileCardViewModel
            {
                UserId = user.Id,
                DisplayName = profileClaims?.GetValueOrDefault(ProfileClaims.DisplayName) ?? "Chưa cập nhật tên",
                Role = primaryRole,
                Bio = profileClaims?.GetValueOrDefault(ProfileClaims.Bio),
                AvatarUrl = profileClaims?.GetValueOrDefault(ProfileClaims.Avatar),
                CanEdit = CanEdit(user)
            });
        }

        return cards;
    }

    private async Task<string> GetPrimaryRoleAsync(IdentityUser user)
    {
        if (await _userManager.IsInRoleAsync(user, AppRoles.Admin))
        {
            return AppRoles.Admin;
        }
        if (await _userManager.IsInRoleAsync(user, AppRoles.CheckIn))
        {
            return AppRoles.CheckIn;
        }
        return AppRoles.Student;
    }

    private async Task<IdentityUser?> GetEditableUserAsync(string? id)
    {
        if (string.IsNullOrWhiteSpace(id) || string.Equals(id, User.FindFirstValue(ClaimTypes.NameIdentifier), StringComparison.Ordinal))
        {
            return await _userManager.GetUserAsync(User);
        }

        return await _userManager.FindByIdAsync(id);
    }

    private bool CanEdit(IdentityUser user) => User.IsInRole(AppRoles.Admin)
        || string.Equals(user.Id, User.FindFirstValue(ClaimTypes.NameIdentifier), StringComparison.Ordinal);

    private static string? GetClaimValue(IEnumerable<Claim> claims, string type) => claims
        .FirstOrDefault(claim => claim.Type == type)?.Value;

    private async Task<IdentityResult> SetUserClaimAsync(IdentityUser user, IList<Claim> existingClaims, string type, string? value)
    {
        var existingClaim = existingClaims.FirstOrDefault(claim => claim.Type == type);
        if (string.IsNullOrEmpty(value))
        {
            return existingClaim == null ? IdentityResult.Success : await _userManager.RemoveClaimAsync(user, existingClaim);
        }

        var replacement = new Claim(type, value);
        if (existingClaim == null)
        {
            return await _userManager.AddClaimAsync(user, replacement);
        }

        if (string.Equals(existingClaim.Value, value, StringComparison.Ordinal))
        {
            return IdentityResult.Success;
        }

        return await _userManager.ReplaceClaimAsync(user, existingClaim, replacement);
    }

    private static async Task<string?> GetImageExtensionAsync(IFormFile file)
    {
        var header = new byte[12];
        await using var stream = file.OpenReadStream();
        var bytesRead = 0;
        while (bytesRead < header.Length)
        {
            var read = await stream.ReadAsync(header.AsMemory(bytesRead));
            if (read == 0)
            {
                break;
            }
            bytesRead += read;
        }
        if (bytesRead >= 8 && header.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
        {
            return ".png";
        }
        if (bytesRead >= 3 && header[0] == 255 && header[1] == 216 && header[2] == 255)
        {
            return ".jpg";
        }
        if (bytesRead >= 12
            && header.AsSpan(0, 4).SequenceEqual("RIFF"u8)
            && header.AsSpan(8, 4).SequenceEqual("WEBP"u8))
        {
            return ".webp";
        }
        return null;
    }

    private async Task<string> SaveAvatarAsync(IFormFile file, string extension)
    {
        var directory = Path.Combine(_environment.WebRootPath, "uploads", "avatars");
        Directory.CreateDirectory(directory);
        var fileName = $"{Guid.NewGuid():N}{extension}";
        var filePath = Path.Combine(directory, fileName);
        var saved = false;
        try
        {
            await using var destination = new FileStream(filePath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await file.CopyToAsync(destination);
            saved = true;
            return $"/uploads/avatars/{fileName}";
        }
        finally
        {
            if (!saved && System.IO.File.Exists(filePath))
            {
                System.IO.File.Delete(filePath);
            }
        }
    }

    private void DeleteStoredAvatar(string? avatarUrl)
    {
        const string prefix = "/uploads/avatars/";
        if (avatarUrl == null || !avatarUrl.StartsWith(prefix, StringComparison.Ordinal))
        {
            return;
        }

        var fileName = Path.GetFileName(avatarUrl);
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return;
        }

        var filePath = Path.Combine(_environment.WebRootPath, "uploads", "avatars", fileName);
        if (System.IO.File.Exists(filePath))
        {
            System.IO.File.Delete(filePath);
        }
    }
}
