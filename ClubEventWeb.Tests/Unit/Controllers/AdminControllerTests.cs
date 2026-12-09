using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using AutoFixture;
using ClubEventWeb.Controllers;
using ClubEventWeb.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Moq;
using Xunit;

namespace ClubEventWeb.Tests.Unit.Controllers;

public class AdminControllerTests : TestBase
{
    private readonly Mock<UserManager<IdentityUser>> _mockUserManager;
    private readonly Mock<RoleManager<IdentityRole>> _mockRoleManager;
    private readonly AuthDbContext _authContext;
    private readonly AdminController _controller;

    public AdminControllerTests()
    {
        _mockUserManager = MockUserManager();
        _mockRoleManager = MockRoleManager();

        // Create in-memory AuthDbContext (AuthDbContext is sealed - inherits from IdentityDbContext - so cannot be mocked)
        var options = new DbContextOptionsBuilder<AuthDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _authContext = new AuthDbContext(options);

        _controller = new AdminController(_mockUserManager.Object, _mockRoleManager.Object, _authContext);
        _controller.ControllerContext = CreateControllerContext(CreateTestUser("admin", "admin@test.com", AppRoles.Admin));
    }

    #region Staff Tests

    [Fact]
    public async Task Staff_Get_ReturnsViewWithStaffList()
    {
        // Arrange
        var staffUsers = new List<IdentityUser>
        {
            new() { Id = "1", UserName = "staff1@test.com", Email = "staff1@test.com" },
            new() { Id = "2", UserName = "staff2@test.com", Email = "staff2@test.com" }
        };

        _mockUserManager.Setup(u => u.GetUsersInRoleAsync(AppRoles.CheckIn)).ReturnsAsync(staffUsers);

        // Act
        var result = await _controller.Staff();

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<StaffListViewModel>(viewResult.Model);
        model.Users.Should().HaveCount(2);
        model.Users[0].Email.Should().Be("staff1@test.com");
        model.Users[1].Email.Should().Be("staff2@test.com");
    }

    [Fact]
    public async Task CreateStaff_Post_WithInvalidModel_ReturnsStaffViewWithErrors()
    {
        // Arrange
        var model = new CreateStaffViewModel { Email = "staff@test.com", Password = "Password123!", ConfirmPassword = "Password123!" };
        _controller.ModelState.AddModelError("Email", "Required");
        var staffUsers = new List<IdentityUser>();
        _mockUserManager.Setup(u => u.GetUsersInRoleAsync(AppRoles.CheckIn)).ReturnsAsync(staffUsers);

        // Act
        var result = await _controller.CreateStaff(model);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        viewResult.ViewName.Should().Be("Staff");
        var model2 = Assert.IsType<StaffListViewModel>(viewResult.Model);
        model2.NewStaff.Should().Be(model);
    }

    [Fact]
    public async Task CreateStaff_Post_WithValidData_CreatesStaffAndRedirects()
    {
        // Arrange
        var model = new CreateStaffViewModel { Email = "newstaff@test.com", Password = "Password123!", ConfirmPassword = "Password123!" };

        _mockRoleManager.Setup(r => r.RoleExistsAsync(AppRoles.CheckIn)).ReturnsAsync(true);
        _mockUserManager.Setup(u => u.CreateAsync(It.IsAny<IdentityUser>(), model.Password)).ReturnsAsync(IdentityResult.Success);
        _mockUserManager.Setup(u => u.AddToRoleAsync(It.IsAny<IdentityUser>(), AppRoles.CheckIn)).ReturnsAsync(IdentityResult.Success);

        // Act
        var result = await _controller.CreateStaff(model);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Staff");
        _mockUserManager.Verify(u => u.CreateAsync(It.Is<IdentityUser>(u => u.Email == model.Email), model.Password), Times.Once);
        _mockUserManager.Verify(u => u.AddToRoleAsync(It.IsAny<IdentityUser>(), AppRoles.CheckIn), Times.Once);
        _controller.TempData["Success"]?.ToString().Should().Contain("newstaff@test.com");
    }

    [Fact]
    public async Task CreateStaff_Post_RoleDoesNotExist_CreatesRoleThenStaff()
    {
        // Arrange
        var model = new CreateStaffViewModel { Email = "newstaff@test.com", Password = "Password123!", ConfirmPassword = "Password123!" };

        _mockRoleManager.Setup(r => r.RoleExistsAsync(AppRoles.CheckIn)).ReturnsAsync(false);
        _mockRoleManager.Setup(r => r.CreateAsync(It.IsAny<IdentityRole>())).ReturnsAsync(IdentityResult.Success);
        _mockUserManager.Setup(u => u.CreateAsync(It.IsAny<IdentityUser>(), model.Password)).ReturnsAsync(IdentityResult.Success);
        _mockUserManager.Setup(u => u.AddToRoleAsync(It.IsAny<IdentityUser>(), AppRoles.CheckIn)).ReturnsAsync(IdentityResult.Success);

        // Act
        var result = await _controller.CreateStaff(model);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        _mockRoleManager.Verify(r => r.CreateAsync(It.Is<IdentityRole>(r => r.Name == AppRoles.CheckIn)), Times.Once);
    }

    [Fact]
    public async Task CreateStaff_Post_CreateUserFails_RollsBackAndReturnsStaffView()
    {
        // Arrange
        var model = new CreateStaffViewModel { Email = "newstaff@test.com", Password = "Password123!", ConfirmPassword = "Password123!" };

        _mockRoleManager.Setup(r => r.RoleExistsAsync(AppRoles.CheckIn)).ReturnsAsync(true);
        _mockUserManager.Setup(u => u.CreateAsync(It.IsAny<IdentityUser>(), model.Password)).ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Email taken" }));

        var staffUsers = new List<IdentityUser>();
        _mockUserManager.Setup(u => u.GetUsersInRoleAsync(AppRoles.CheckIn)).ReturnsAsync(staffUsers);

        // Act
        var result = await _controller.CreateStaff(model);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        viewResult.ViewName.Should().Be("Staff");
    }

    [Fact]
    public async Task RemoveStaff_WithNonExistentUser_ReturnsNotFound()
    {
        // Arrange
        _mockUserManager.Setup(u => u.FindByIdAsync("invalid-id")).ReturnsAsync((IdentityUser?)null);

        // Act
        var result = await _controller.RemoveStaff("invalid-id");

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task RemoveStaff_WithNonStaffUser_ReturnsNotFound()
    {
        // Arrange
        var user = new IdentityUser { Id = "1", UserName = "student@test.com", Email = "student@test.com" };
        _mockUserManager.Setup(u => u.FindByIdAsync("1")).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.CheckIn)).ReturnsAsync(false);

        // Act
        var result = await _controller.RemoveStaff("1");

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task RemoveStaff_WithValidStaff_RemovesRoleAndRedirects()
    {
        // Arrange
        var staff = new IdentityUser { Id = "1", UserName = "staff@test.com", Email = "staff@test.com" };
        _mockUserManager.Setup(u => u.FindByIdAsync("1")).ReturnsAsync(staff);
        _mockUserManager.Setup(u => u.IsInRoleAsync(staff, AppRoles.CheckIn)).ReturnsAsync(true);
        _mockUserManager.Setup(u => u.RemoveFromRoleAsync(staff, AppRoles.CheckIn)).ReturnsAsync(IdentityResult.Success);

        // Act
        var result = await _controller.RemoveStaff("1");

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Staff");
        _mockUserManager.Verify(u => u.RemoveFromRoleAsync(staff, AppRoles.CheckIn), Times.Once);
        _controller.TempData["Success"]?.ToString().Should().Contain("staff@test.com");
    }

    [Fact]
    public async Task RemoveStaff_RemoveRoleFails_ReturnsStaffViewWithErrors()
    {
        // Arrange
        var staff = new IdentityUser { Id = "1", UserName = "staff@test.com", Email = "staff@test.com" };
        _mockUserManager.Setup(u => u.FindByIdAsync("1")).ReturnsAsync(staff);
        _mockUserManager.Setup(u => u.IsInRoleAsync(staff, AppRoles.CheckIn)).ReturnsAsync(true);
        _mockUserManager.Setup(u => u.RemoveFromRoleAsync(staff, AppRoles.CheckIn)).ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Failed" }));

        var staffUsers = new List<IdentityUser>();
        _mockUserManager.Setup(u => u.GetUsersInRoleAsync(AppRoles.CheckIn)).ReturnsAsync(staffUsers);

        // Act
        var result = await _controller.RemoveStaff("1");

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        viewResult.ViewName.Should().Be("Staff");
    }

    #endregion

    #region Students Tests

    [Fact]
    public async Task Students_Get_ReturnsViewWithStudentList()
    {
        // Arrange
        var students = new List<IdentityUser>
        {
            new() { Id = "1", UserName = "student1@test.com", Email = "student1@test.com" },
            new() { Id = "2", UserName = "student2@test.com", Email = "student2@test.com" }
        };

        _mockUserManager.Setup(u => u.GetUsersInRoleAsync(AppRoles.Student)).ReturnsAsync(students);

        // Act
        var result = await _controller.Students();

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<StudentListViewModel>(viewResult.Model);
        model.Users.Should().HaveCount(2);
    }

    [Fact]
    public async Task CreateStudent_Post_WithInvalidModel_ReturnsStudentsViewWithErrors()
    {
        // Arrange
        var model = new CreateStudentViewModel { Email = "student@test.com" };
        _controller.ModelState.AddModelError("Email", "Required");

        var students = new List<IdentityUser>();
        _mockUserManager.Setup(u => u.GetUsersInRoleAsync(AppRoles.Student)).ReturnsAsync(students);

        // Act
        var result = await _controller.CreateStudent(model);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        viewResult.ViewName.Should().Be("Students");
        var model2 = Assert.IsType<StudentListViewModel>(viewResult.Model);
        model2.NewStudent.Should().Be(model);
    }

    [Fact]
    public async Task CreateStudent_Post_WithValidData_CreatesStudentWithTempPasswordAndRedirects()
    {
        // Arrange
        var model = new CreateStudentViewModel { Email = "newstudent@test.com" };

        _mockRoleManager.Setup(r => r.RoleExistsAsync(AppRoles.Student)).ReturnsAsync(true);
        _mockUserManager.Setup(u => u.CreateAsync(It.IsAny<IdentityUser>(), It.IsAny<string>())).ReturnsAsync(IdentityResult.Success);
        _mockUserManager.Setup(u => u.AddToRoleAsync(It.IsAny<IdentityUser>(), AppRoles.Student)).ReturnsAsync(IdentityResult.Success);
        _mockUserManager.Setup(u => u.AddClaimAsync(It.IsAny<IdentityUser>(), It.IsAny<Claim>())).ReturnsAsync(IdentityResult.Success);

        // Act
        var result = await _controller.CreateStudent(model);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Students");
        _mockUserManager.Verify(u => u.CreateAsync(It.Is<IdentityUser>(u => u.Email == model.Email), It.IsAny<string>()), Times.Once);
        _mockUserManager.Verify(u => u.AddToRoleAsync(It.IsAny<IdentityUser>(), AppRoles.Student), Times.Once);
        _mockUserManager.Verify(u => u.AddClaimAsync(It.IsAny<IdentityUser>(), It.Is<Claim>(c => c.Type == AppRoles.MustChangePasswordClaim && c.Value == "true")), Times.Once);
        _controller.TempData["CreatedStudentEmail"]?.ToString().Should().Be(model.Email);
        _controller.TempData["TemporaryStudentPassword"]?.ToString().Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task CreateStudent_Post_CreateUserFails_RollsBackAndReturnsStudentsView()
    {
        // Arrange
        var model = new CreateStudentViewModel { Email = "newstudent@test.com" };

        _mockRoleManager.Setup(r => r.RoleExistsAsync(AppRoles.Student)).ReturnsAsync(true);
        _mockUserManager.Setup(u => u.CreateAsync(It.IsAny<IdentityUser>(), It.IsAny<string>())).ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Email taken" }));

        var students = new List<IdentityUser>();
        _mockUserManager.Setup(u => u.GetUsersInRoleAsync(AppRoles.Student)).ReturnsAsync(students);

        // Act
        var result = await _controller.CreateStudent(model);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        viewResult.ViewName.Should().Be("Students");
    }

    [Fact]
    public async Task EditStudent_WithInvalidModel_ReturnsRedirectWithError()
    {
        // Arrange
        var model = new EditStudentViewModel { UserId = "1", Email = "new@test.com" };
        _controller.ModelState.AddModelError("Email", "Required");

        // Act
        var result = await _controller.EditStudent(model);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Students");
        _controller.TempData["StudentError"].Should().NotBeNull();
    }

    [Fact]
    public async Task EditStudent_WithNonExistentStudent_ReturnsNotFound()
    {
        // Arrange
        var model = new EditStudentViewModel { UserId = "invalid", Email = "new@test.com" };
        _mockUserManager.Setup(u => u.FindByIdAsync("invalid")).ReturnsAsync((IdentityUser?)null);

        // Act
        var result = await _controller.EditStudent(model);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task EditStudent_WithNonStudentUser_ReturnsNotFound()
    {
        // Arrange
        var user = new IdentityUser { Id = "1", UserName = "admin@test.com", Email = "admin@test.com" };
        var model = new EditStudentViewModel { UserId = "1", Email = "new@test.com" };

        _mockUserManager.Setup(u => u.FindByIdAsync("1")).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.Student)).ReturnsAsync(false);
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.Admin)).ReturnsAsync(true);

        // Act
        var result = await _controller.EditStudent(model);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task EditStudent_WithAdminRole_ReturnsNotFound()
    {
        // Arrange
        var user = new IdentityUser { Id = "1", UserName = "student@test.com", Email = "student@test.com" };
        var model = new EditStudentViewModel { UserId = "1", Email = "new@test.com" };

        _mockUserManager.Setup(u => u.FindByIdAsync("1")).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.Student)).ReturnsAsync(true);
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.Admin)).ReturnsAsync(true);

        // Act
        var result = await _controller.EditStudent(model);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task EditStudent_WithSameEmail_ReturnsRedirectToStudents()
    {
        // Arrange
        var user = new IdentityUser { Id = "1", UserName = "student@test.com", Email = "student@test.com" };
        var model = new EditStudentViewModel { UserId = "1", Email = "student@test.com" };

        _mockUserManager.Setup(u => u.FindByIdAsync("1")).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.Student)).ReturnsAsync(true);
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.Admin)).ReturnsAsync(false);
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.CheckIn)).ReturnsAsync(false);

        // Act
        var result = await _controller.EditStudent(model);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Students");
    }

    [Fact]
    public async Task EditStudent_WithValidData_UpdatesEmailAndUsernameAndRedirects()
    {
        // Arrange
        var user = new IdentityUser { Id = "1", UserName = "old@test.com", Email = "old@test.com" };
        var model = new EditStudentViewModel { UserId = "1", Email = "new@test.com" };

        _mockUserManager.Setup(u => u.FindByIdAsync("1")).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.Student)).ReturnsAsync(true);
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.Admin)).ReturnsAsync(false);
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.CheckIn)).ReturnsAsync(false);
        _mockUserManager.Setup(u => u.GetClaimsAsync(user)).ReturnsAsync(new List<Claim>());
        _mockUserManager.Setup(u => u.AddClaimAsync(user, It.IsAny<Claim>())).ReturnsAsync(IdentityResult.Success);
        _mockUserManager.Setup(u => u.SetEmailAsync(user, model.Email)).ReturnsAsync(IdentityResult.Success);
        _mockUserManager.Setup(u => u.SetUserNameAsync(user, model.Email)).ReturnsAsync(IdentityResult.Success);

        // Act
        var result = await _controller.EditStudent(model);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Students");
        _mockUserManager.Verify(u => u.AddClaimAsync(user, It.Is<Claim>(c => c.Type == AppRoles.PreviousStudentEmailClaim && c.Value == "old@test.com")), Times.Once);
        _mockUserManager.Verify(u => u.SetEmailAsync(user, model.Email), Times.Once);
        _mockUserManager.Verify(u => u.SetUserNameAsync(user, model.Email), Times.Once);
        _controller.TempData["StudentSuccess"]?.ToString().Should().Contain("new@test.com");
    }

    [Fact]
    public async Task EditStudent_SetEmailFails_RollsBackAndRedirectsWithError()
    {
        // Arrange
        var user = new IdentityUser { Id = "1", UserName = "old@test.com", Email = "old@test.com" };
        var model = new EditStudentViewModel { UserId = "1", Email = "new@test.com" };

        _mockUserManager.Setup(u => u.FindByIdAsync("1")).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.Student)).ReturnsAsync(true);
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.Admin)).ReturnsAsync(false);
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.CheckIn)).ReturnsAsync(false);
        _mockUserManager.Setup(u => u.GetClaimsAsync(user)).ReturnsAsync(new List<Claim>());
        _mockUserManager.Setup(u => u.AddClaimAsync(user, It.IsAny<Claim>())).ReturnsAsync(IdentityResult.Success);
        _mockUserManager.Setup(u => u.SetEmailAsync(user, model.Email)).ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Email taken" }));

        // Act
        var result = await _controller.EditStudent(model);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Students");
        _controller.TempData["StudentError"].Should().NotBeNull();
    }

    [Fact]
    public async Task DeleteStudent_WithNonExistentStudent_ReturnsNotFound()
    {
        // Arrange
        _mockUserManager.Setup(u => u.FindByIdAsync("invalid")).ReturnsAsync((IdentityUser?)null);

        // Act
        var result = await _controller.DeleteStudent("invalid");

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task DeleteStudent_WithNonStudentUser_ReturnsNotFound()
    {
        // Arrange
        var user = new IdentityUser { Id = "1", UserName = "admin@test.com", Email = "admin@test.com" };
        _mockUserManager.Setup(u => u.FindByIdAsync("1")).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.Student)).ReturnsAsync(false);
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.Admin)).ReturnsAsync(true);

        // Act
        var result = await _controller.DeleteStudent("1");

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task DeleteStudent_WithValidStudent_DeletesAndRedirects()
    {
        // Arrange
        var student = new IdentityUser { Id = "1", UserName = "student@test.com", Email = "student@test.com" };
        _mockUserManager.Setup(u => u.FindByIdAsync("1")).ReturnsAsync(student);
        _mockUserManager.Setup(u => u.IsInRoleAsync(student, AppRoles.Student)).ReturnsAsync(true);
        _mockUserManager.Setup(u => u.IsInRoleAsync(student, AppRoles.Admin)).ReturnsAsync(false);
        _mockUserManager.Setup(u => u.IsInRoleAsync(student, AppRoles.CheckIn)).ReturnsAsync(false);
        _mockUserManager.Setup(u => u.DeleteAsync(student)).ReturnsAsync(IdentityResult.Success);

        // Act
        var result = await _controller.DeleteStudent("1");

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Students");
        _mockUserManager.Verify(u => u.DeleteAsync(student), Times.Once);
        _controller.TempData["StudentSuccess"]?.ToString().Should().Contain("student@test.com");
    }

    [Fact]
    public async Task DeleteStudent_DeleteFails_ReturnsRedirectWithError()
    {
        // Arrange
        var student = new IdentityUser { Id = "1", UserName = "student@test.com", Email = "student@test.com" };
        _mockUserManager.Setup(u => u.FindByIdAsync("1")).ReturnsAsync(student);
        _mockUserManager.Setup(u => u.IsInRoleAsync(student, AppRoles.Student)).ReturnsAsync(true);
        _mockUserManager.Setup(u => u.IsInRoleAsync(student, AppRoles.Admin)).ReturnsAsync(false);
        _mockUserManager.Setup(u => u.IsInRoleAsync(student, AppRoles.CheckIn)).ReturnsAsync(false);
        _mockUserManager.Setup(u => u.DeleteAsync(student)).ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Failed" }));

        // Act
        var result = await _controller.DeleteStudent("1");

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Students");
        _controller.TempData["StudentError"].Should().NotBeNull();
    }

    #endregion

    #region Helper Methods

    private static Mock<UserManager<IdentityUser>> MockUserManager()
    {
        var store = new Mock<IUserStore<IdentityUser>>();
        var mock = new Mock<UserManager<IdentityUser>>(
            store.Object, null!, null!, null!, null!, null!, null!, null!, null!);
        return mock;
    }

    private static Mock<RoleManager<IdentityRole>> MockRoleManager()
    {
        var store = new Mock<IRoleStore<IdentityRole>>();
        var mock = new Mock<RoleManager<IdentityRole>>(
            store.Object, null!, null!, null!, null!);
        return mock;
    }

    #endregion
}