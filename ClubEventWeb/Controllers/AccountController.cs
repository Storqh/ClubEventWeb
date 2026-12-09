using System.Security.Cryptography;
using System.Text;
using ClubEventWeb.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.Data;

public sealed class AccountController : Controller
{
    private readonly UserManager<IdentityUser> _userManager;
    private readonly SignInManager<IdentityUser> _signInManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly AuthDbContext _authContext;
    private readonly IConfiguration _configuration;

    public AccountController(
        UserManager<IdentityUser> userManager,
        SignInManager<IdentityUser> signInManager,
        RoleManager<IdentityRole> roleManager,
        AuthDbContext authContext,
        IConfiguration configuration)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _roleManager = roleManager;
        _authContext = authContext;
        _configuration = configuration;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("AuthPolicy")]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _signInManager.PasswordSignInAsync(model.Email, model.Password, model.RememberMe, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            var user = await _userManager.FindByNameAsync(model.Email);
            if (user != null)
            {
                var claims = await _userManager.GetClaimsAsync(user);
                if (claims.Any(claim => claim.Type == AppRoles.MustChangePasswordClaim && claim.Value == "true"))
                {
                    return RedirectToAction(nameof(ChangeInitialPassword));
                }

                if (await _userManager.IsInRoleAsync(user, AppRoles.Student) && !Url.IsLocalUrl(model.ReturnUrl))
                {
                    return RedirectToAction("MyEvents", "Attendee");
                }
            }

            return Url.IsLocalUrl(model.ReturnUrl)
                ? LocalRedirect(model.ReturnUrl!)
                : RedirectToAction("Index", "Events");
        }

        ModelState.AddModelError(string.Empty, result.IsLockedOut
            ? "Tài khoản tạm khóa do đăng nhập sai nhiều lần. Vui lòng thử lại sau."
            : "Email hoặc mật khẩu không chính xác.");
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> SetupAdmin()
    {
        if (string.IsNullOrWhiteSpace(_configuration["Bootstrap:SetupKey"]) || await _userManager.Users.AnyAsync())
        {
            return NotFound();
        }

        return View(new InitialAdminViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("AuthPolicy")]
    public async Task<IActionResult> SetupAdmin(InitialAdminViewModel model)
    {
        var configuredKey = _configuration["Bootstrap:SetupKey"];
        if (string.IsNullOrWhiteSpace(configuredKey))
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var suppliedKey = Encoding.UTF8.GetBytes(model.SetupKey);
        var expectedKey = Encoding.UTF8.GetBytes(configuredKey);
        if (!CryptographicOperations.FixedTimeEquals(suppliedKey, expectedKey))
        {
            ModelState.AddModelError(nameof(model.SetupKey), "Khóa thiết lập không hợp lệ.");
            return View(model);
        }

        await using var transaction = await _authContext.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (await _userManager.Users.AnyAsync())
        {
            await transaction.RollbackAsync();
            return NotFound();
        }

        var adminRole = await _roleManager.FindByNameAsync(AppRoles.Admin);
        if (adminRole == null)
        {
            var roleResult = await _roleManager.CreateAsync(new IdentityRole(AppRoles.Admin));
            if (!roleResult.Succeeded)
            {
                await transaction.RollbackAsync();
                AddIdentityErrors(roleResult);
                return View(model);
            }
        }

        var checkInRole = await _roleManager.FindByNameAsync(AppRoles.CheckIn);
        if (checkInRole == null)
        {
            var roleResult = await _roleManager.CreateAsync(new IdentityRole(AppRoles.CheckIn));
            if (!roleResult.Succeeded)
            {
                await transaction.RollbackAsync();
                AddIdentityErrors(roleResult);
                return View(model);
            }
        }

        var admin = new IdentityUser { UserName = model.Email, Email = model.Email, EmailConfirmed = true };
        var createResult = await _userManager.CreateAsync(admin, model.Password);
        if (!createResult.Succeeded)
        {
            await transaction.RollbackAsync();
            AddIdentityErrors(createResult);
            return View(model);
        }

        var addRoleResult = await _userManager.AddToRoleAsync(admin, AppRoles.Admin);
        if (!addRoleResult.Succeeded)
        {
            await transaction.RollbackAsync();
            AddIdentityErrors(addRoleResult);
            return View(model);
        }

        await transaction.CommitAsync();
        await _signInManager.SignInAsync(admin, isPersistent: false);
        return RedirectToAction("Index", "Events");
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> ChangeInitialPassword()
    {
        if (!await HasMustChangePasswordClaimAsync())
        {
            return User.IsInRole(AppRoles.Student)
                ? RedirectToAction("MyEvents", "Attendee")
                : RedirectToAction("Index", "Events");
        }

        return View(new ChangeInitialPasswordViewModel());
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeInitialPassword(ChangeInitialPasswordViewModel model)
    {
        if (!await HasMustChangePasswordClaimAsync())
        {
            return User.IsInRole(AppRoles.Student)
                ? RedirectToAction("MyEvents", "Attendee")
                : RedirectToAction("Index", "Events");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.GetUserAsync(User);
        if (user == null)
        {
            await _signInManager.SignOutAsync();
            return RedirectToAction(nameof(Login));
        }

        var changeResult = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
        if (!changeResult.Succeeded)
        {
            AddIdentityErrors(changeResult);
            return View(model);
        }

        var passwordClaim = (await _userManager.GetClaimsAsync(user))
            .FirstOrDefault(claim => claim.Type == AppRoles.MustChangePasswordClaim && claim.Value == "true");
        if (passwordClaim != null)
        {
            var removeResult = await _userManager.RemoveClaimAsync(user, passwordClaim);
            if (!removeResult.Succeeded)
            {
                AddIdentityErrors(removeResult);
                return View(model);
            }
        }

        await _signInManager.RefreshSignInAsync(user);
        TempData["PasswordChanged"] = true;
        return RedirectToAction("MyEvents", "Attendee");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult AccessDenied() => View();

    private async Task<bool> HasMustChangePasswordClaimAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null)
        {
            return false;
        }

        var claims = await _userManager.GetClaimsAsync(user);
        return claims.Any(claim => claim.Type == AppRoles.MustChangePasswordClaim && claim.Value == "true");
    }

    private void AddIdentityErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }
    }
}
