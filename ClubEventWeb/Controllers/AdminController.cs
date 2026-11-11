using System.Data;
using System.Security.Cryptography;
using ClubEventWeb.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

[Authorize(Roles = AppRoles.Admin)]
public sealed class AdminController : Controller
{
    private readonly UserManager<IdentityUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly AuthDbContext _authContext;

    public AdminController(UserManager<IdentityUser> userManager, RoleManager<IdentityRole> roleManager, AuthDbContext authContext)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _authContext = authContext;
    }

    [HttpGet]
    public async Task<IActionResult> Staff()
    {
        var users = await _userManager.GetUsersInRoleAsync(AppRoles.CheckIn);
        return View(new StaffListViewModel { Users = users.OrderBy(user => user.Email).ToArray() });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateStaff([Bind(Prefix = "NewStaff")] CreateStaffViewModel model)
    {
        if (!ModelState.IsValid)
        {
            var users = await _userManager.GetUsersInRoleAsync(AppRoles.CheckIn);
            return View("Staff", new StaffListViewModel { Users = users.OrderBy(user => user.Email).ToArray(), NewStaff = model });
        }

        await using var transaction = await _authContext.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (!await _roleManager.RoleExistsAsync(AppRoles.CheckIn))
        {
            var roleResult = await _roleManager.CreateAsync(new IdentityRole(AppRoles.CheckIn));
            if (!roleResult.Succeeded)
            {
                await transaction.RollbackAsync();
                AddIdentityErrors(roleResult);
                return await StaffWithErrorsAsync(model);
            }
        }

        var staff = new IdentityUser { UserName = model.Email, Email = model.Email, EmailConfirmed = true };
        var createResult = await _userManager.CreateAsync(staff, model.Password);
        if (!createResult.Succeeded)
        {
            await transaction.RollbackAsync();
            AddIdentityErrors(createResult);
            return await StaffWithErrorsAsync(model);
        }

        var roleAssignment = await _userManager.AddToRoleAsync(staff, AppRoles.CheckIn);
        if (!roleAssignment.Succeeded)
        {
            await transaction.RollbackAsync();
            AddIdentityErrors(roleAssignment);
            return await StaffWithErrorsAsync(model);
        }

        await transaction.CommitAsync();
        TempData["Success"] = $"Đã tạo tài khoản nhân viên Check-in {staff.Email}.";
        TempData["SuccessEn"] = $"Created Check-in staff account {staff.Email}.";
        return RedirectToAction(nameof(Staff));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveStaff(string userId)
    {
        var staff = await _userManager.FindByIdAsync(userId);
        if (staff == null || !await _userManager.IsInRoleAsync(staff, AppRoles.CheckIn))
        {
            return NotFound();
        }

        var result = await _userManager.RemoveFromRoleAsync(staff, AppRoles.CheckIn);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
            return await StaffWithErrorsAsync(new CreateStaffViewModel());
        }

        TempData["Success"] = $"Đã thu hồi quyền Check-in của {staff.Email}.";
        TempData["SuccessEn"] = $"Revoked Check-in access for {staff.Email}.";
        return RedirectToAction(nameof(Staff));
    }

    [HttpGet]
    public async Task<IActionResult> Students()
    {
        var users = await _userManager.GetUsersInRoleAsync(AppRoles.Student);
        return View(new StudentListViewModel { Users = users.OrderBy(user => user.Email).ToArray() });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateStudent([Bind(Prefix = "NewStudent")] CreateStudentViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return await StudentsWithErrorsAsync(model);
        }

        await using var transaction = await _authContext.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (!await _roleManager.RoleExistsAsync(AppRoles.Student))
        {
            var roleResult = await _roleManager.CreateAsync(new IdentityRole(AppRoles.Student));
            if (!roleResult.Succeeded)
            {
                await transaction.RollbackAsync();
                AddIdentityErrors(roleResult);
                return await StudentsWithErrorsAsync(model);
            }
        }

        var temporaryPassword = GenerateTemporaryPassword();
        var student = new IdentityUser { UserName = model.Email, Email = model.Email, EmailConfirmed = true };
        var createResult = await _userManager.CreateAsync(student, temporaryPassword);
        if (!createResult.Succeeded)
        {
            await transaction.RollbackAsync();
            AddIdentityErrors(createResult);
            return await StudentsWithErrorsAsync(model);
        }

        var roleResultForStudent = await _userManager.AddToRoleAsync(student, AppRoles.Student);
        if (!roleResultForStudent.Succeeded)
        {
            await transaction.RollbackAsync();
            AddIdentityErrors(roleResultForStudent);
            return await StudentsWithErrorsAsync(model);
        }

        var claimResult = await _userManager.AddClaimAsync(student, new System.Security.Claims.Claim(AppRoles.MustChangePasswordClaim, "true"));
        if (!claimResult.Succeeded)
        {
            await transaction.RollbackAsync();
            AddIdentityErrors(claimResult);
            return await StudentsWithErrorsAsync(model);
        }

        await transaction.CommitAsync();
        TempData["CreatedStudentEmail"] = student.Email;
        TempData["TemporaryStudentPassword"] = temporaryPassword;
        return RedirectToAction(nameof(Students));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditStudent(EditStudentViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["StudentError"] = "Email không hợp lệ. / The email address is invalid.";
            return RedirectToAction(nameof(Students));
        }

        var student = await _userManager.FindByIdAsync(model.UserId);
        if (student == null || !await _userManager.IsInRoleAsync(student, AppRoles.Student)
            || await _userManager.IsInRoleAsync(student, AppRoles.Admin)
            || await _userManager.IsInRoleAsync(student, AppRoles.CheckIn))
        {
            return NotFound();
        }

        if (string.Equals(student.Email, model.Email, StringComparison.OrdinalIgnoreCase))
        {
            return RedirectToAction(nameof(Students));
        }

        await using var transaction = await _authContext.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var claims = await _userManager.GetClaimsAsync(student);
        if (!string.IsNullOrWhiteSpace(student.Email)
            && !claims.Any(claim => claim.Type == AppRoles.PreviousStudentEmailClaim && string.Equals(claim.Value, student.Email, StringComparison.OrdinalIgnoreCase)))
        {
            var claimResult = await _userManager.AddClaimAsync(student, new System.Security.Claims.Claim(AppRoles.PreviousStudentEmailClaim, student.Email));
            if (!claimResult.Succeeded)
            {
                await transaction.RollbackAsync();
                TempData["StudentError"] = string.Join(" ", claimResult.Errors.Select(error => error.Description));
                return RedirectToAction(nameof(Students));
            }
        }

        var emailResult = await _userManager.SetEmailAsync(student, model.Email);
        if (!emailResult.Succeeded)
        {
            await transaction.RollbackAsync();
            TempData["StudentError"] = string.Join(" ", emailResult.Errors.Select(error => error.Description));
            return RedirectToAction(nameof(Students));
        }

        var usernameResult = await _userManager.SetUserNameAsync(student, model.Email);
        if (!usernameResult.Succeeded)
        {
            await transaction.RollbackAsync();
            TempData["StudentError"] = string.Join(" ", usernameResult.Errors.Select(error => error.Description));
            return RedirectToAction(nameof(Students));
        }

        await transaction.CommitAsync();
        TempData["StudentSuccess"] = $"Đã cập nhật email tài khoản {model.Email}. / Updated account email to {model.Email}.";
        return RedirectToAction(nameof(Students));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteStudent(string userId)
    {
        var student = await _userManager.FindByIdAsync(userId);
        if (student == null || !await _userManager.IsInRoleAsync(student, AppRoles.Student)
            || await _userManager.IsInRoleAsync(student, AppRoles.Admin)
            || await _userManager.IsInRoleAsync(student, AppRoles.CheckIn))
        {
            return NotFound();
        }

        var email = student.Email;
        var result = await _userManager.DeleteAsync(student);
        if (!result.Succeeded)
        {
            TempData["StudentError"] = string.Join(" ", result.Errors.Select(error => error.Description));
            return RedirectToAction(nameof(Students));
        }

        TempData["StudentSuccess"] = $"Đã xóa tài khoản {email}. / Deleted account {email}.";
        return RedirectToAction(nameof(Students));
    }

    private async Task<IActionResult> StaffWithErrorsAsync(CreateStaffViewModel model)
    {
        var users = await _userManager.GetUsersInRoleAsync(AppRoles.CheckIn);
        return View("Staff", new StaffListViewModel { Users = users.OrderBy(user => user.Email).ToArray(), NewStaff = model });
    }

    private async Task<IActionResult> StudentsWithErrorsAsync(CreateStudentViewModel model)
    {
        var users = await _userManager.GetUsersInRoleAsync(AppRoles.Student);
        return View("Students", new StudentListViewModel { Users = users.OrderBy(user => user.Email).ToArray(), NewStudent = model });
    }

    private static string GenerateTemporaryPassword()
    {
        const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        const string lower = "abcdefghijkmnopqrstuvwxyz";
        const string digits = "23456789";
        const string symbols = "!@$?_-";
        const string all = upper + lower + digits + symbols;
        var password = new char[16];
        password[0] = upper[RandomNumberGenerator.GetInt32(upper.Length)];
        password[1] = lower[RandomNumberGenerator.GetInt32(lower.Length)];
        password[2] = digits[RandomNumberGenerator.GetInt32(digits.Length)];
        password[3] = symbols[RandomNumberGenerator.GetInt32(symbols.Length)];
        for (var index = 4; index < password.Length; index++)
        {
            password[index] = all[RandomNumberGenerator.GetInt32(all.Length)];
        }
        for (var index = password.Length - 1; index > 0; index--)
        {
            var swapIndex = RandomNumberGenerator.GetInt32(index + 1);
            (password[index], password[swapIndex]) = (password[swapIndex], password[index]);
        }
        return new string(password);
    }

    private void AddIdentityErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }
    }
}
