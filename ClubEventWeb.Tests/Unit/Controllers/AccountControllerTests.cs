using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using AutoFixture;
using ClubEventWeb.Controllers;
using ClubEventWeb.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Moq;
using Xunit;

namespace ClubEventWeb.Tests.Unit.Controllers;

public class AccountControllerTests : TestBase
{
    private readonly Mock<UserManager<IdentityUser>> _mockUserManager;
    private readonly Mock<SignInManager<IdentityUser>> _mockSignInManager;
    private readonly Mock<RoleManager<IdentityRole>> _mockRoleManager;
    private readonly Mock<AuthDbContext> _mockAuthContext;
    private readonly Mock<IConfiguration> _mockConfiguration;
    private readonly AccountController _controller;

    public AccountControllerTests()
    {
        _mockUserManager = MockUserManager();
        _mockSignInManager = MockSignInManager(_mockUserManager.Object);
        _mockRoleManager = MockRoleManager();
        _mockAuthContext = new Mock<AuthDbContext>();
        _mockConfiguration = new Mock<IConfiguration>();

        _controller = new AccountController(
            _mockUserManager.Object,
            _mockSignInManager.Object,
            _mockRoleManager.Object,
            _mockAuthContext.Object,
            _mockConfiguration.Object);
    }

    #region Login Tests

    [Fact]
    public void Login_Get_ReturnsViewWithModel()
    {
        // Act
        var result = _controller.Login("return-url");

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<LoginViewModel>(viewResult.Model);
        model.ReturnUrl.Should().Be("return-url");
    }

    [Fact]
    public async Task Login_Post_WithInvalidModel_ReturnsViewWithModel()
    {
        // Arrange
        var model = TestFixtures.CreateLoginViewModel();
        _controller.ModelState.AddModelError("Email", "Required");

        // Act
        var result = await _controller.Login(model);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        viewResult.Model.Should().Be(model);
    }

    [Fact]
    public async Task Login_Post_WithValidCredentials_SucceededNoMustChangePassword_RedirectsToEventsIndex()
    {
        // Arrange
        var model = TestFixtures.CreateLoginViewModel();
        var user = new IdentityUser { UserName = model.Email, Email = model.Email };

        _mockSignInManager.Setup(s => s.PasswordSignInAsync(model.Email, model.Password, model.RememberMe, true))
            .ReturnsAsync(Microsoft.AspNetCore.Identity.SignInResult.Success);
        _mockUserManager.Setup(u => u.FindByNameAsync(model.Email)).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.GetClaimsAsync(user)).ReturnsAsync(new List<Claim>());
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.Student)).ReturnsAsync(false);

        // Act
        var result = await _controller.Login(model);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Index");
        redirectResult.ControllerName.Should().Be("Events");
    }

    [Fact]
    public async Task Login_Post_WithValidCredentials_HasMustChangePasswordClaim_RedirectsToChangeInitialPassword()
    {
        // Arrange
        var model = TestFixtures.CreateLoginViewModel();
        var user = new IdentityUser { UserName = model.Email, Email = model.Email };
        var claims = new List<Claim> { new Claim(AppRoles.MustChangePasswordClaim, "true") };

        _mockSignInManager.Setup(s => s.PasswordSignInAsync(model.Email, model.Password, model.RememberMe, true))
            .ReturnsAsync(Microsoft.AspNetCore.Identity.SignInResult.Success);
        _mockUserManager.Setup(u => u.FindByNameAsync(model.Email)).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.GetClaimsAsync(user)).ReturnsAsync(claims);

        // Act
        var result = await _controller.Login(model);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("ChangeInitialPassword");
    }

    [Fact]
    public async Task Login_Post_WithValidCredentials_StudentRoleNoLocalReturnUrl_RedirectsToMyEvents()
    {
        // Arrange
        var model = TestFixtures.CreateLoginViewModel(returnUrl: "http://external.com");
        var user = new IdentityUser { UserName = model.Email, Email = model.Email };

        _mockSignInManager.Setup(s => s.PasswordSignInAsync(model.Email, model.Password, model.RememberMe, true))
            .ReturnsAsync(Microsoft.AspNetCore.Identity.SignInResult.Success);
        _mockUserManager.Setup(u => u.FindByNameAsync(model.Email)).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.GetClaimsAsync(user)).ReturnsAsync(new List<Claim>());
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.Student)).ReturnsAsync(true);

        // Act
        var result = await _controller.Login(model);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("MyEvents");
        redirectResult.ControllerName.Should().Be("Attendee");
    }

    [Fact]
    public async Task Login_Post_WithValidCredentials_LocalReturnUrl_RedirectsToReturnUrl()
    {
        // Arrange
        var model = TestFixtures.CreateLoginViewModel(returnUrl: "/Events/Index");
        var user = new IdentityUser { UserName = model.Email, Email = model.Email };

        _mockSignInManager.Setup(s => s.PasswordSignInAsync(model.Email, model.Password, model.RememberMe, true))
            .ReturnsAsync(Microsoft.AspNetCore.Identity.SignInResult.Success);
        _mockUserManager.Setup(u => u.FindByNameAsync(model.Email)).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.GetClaimsAsync(user)).ReturnsAsync(new List<Claim>());
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.Student)).ReturnsAsync(false);

        // Act
        var result = await _controller.Login(model);

        // Assert
        var localRedirectResult = Assert.IsType<LocalRedirectResult>(result);
        localRedirectResult.Url.Should().Be("/Events/Index");
    }

    [Fact]
    public async Task Login_Post_WithLockedOutAccount_ReturnsViewWithError()
    {
        // Arrange
        var model = TestFixtures.CreateLoginViewModel();

        _mockSignInManager.Setup(s => s.PasswordSignInAsync(model.Email, model.Password, model.RememberMe, true))
            .ReturnsAsync(Microsoft.AspNetCore.Identity.SignInResult.LockedOut);

        // Act
        var result = await _controller.Login(model);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        _controller.ModelState[string.Empty]!.Errors.Should().ContainSingle(e => e.ErrorMessage.Contains("tạm khóa"));
    }

    [Fact]
    public async Task Login_Post_WithFailedSignIn_ReturnsViewWithError()
    {
        // Arrange
        var model = TestFixtures.CreateLoginViewModel();

        _mockSignInManager.Setup(s => s.PasswordSignInAsync(model.Email, model.Password, model.RememberMe, true))
            .ReturnsAsync(Microsoft.AspNetCore.Identity.SignInResult.Failed);

        // Act
        var result = await _controller.Login(model);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        _controller.ModelState[string.Empty]!.Errors.Should().ContainSingle(e => e.ErrorMessage.Contains("không chính xác"));
    }

    #endregion

    #region SetupAdmin Tests

    [Fact]
    public async Task SetupAdmin_Get_WithNoSetupKey_ReturnsNotFound()
    {
        // Arrange
        _mockConfiguration.Setup(c => c["Bootstrap:SetupKey"]).Returns((string?)null);

        // Act
        var result = await _controller.SetupAdmin();

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task SetupAdmin_Get_WithExistingUsers_ReturnsNotFound()
    {
        // Arrange
        _mockConfiguration.Setup(c => c["Bootstrap:SetupKey"]).Returns("valid-key");
        _mockUserManager.Setup(u => u.Users.AnyAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act
        var result = await _controller.SetupAdmin();

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task SetupAdmin_Get_WithValidSetupKeyAndNoUsers_ReturnsViewWithModel()
    {
        // Arrange
        _mockConfiguration.Setup(c => c["Bootstrap:SetupKey"]).Returns("valid-key");
        _mockUserManager.Setup(u => u.Users.AnyAsync(It.IsAny<CancellationToken>())).ReturnsAsync(false);

        // Act
        var result = await _controller.SetupAdmin();

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        viewResult.Model.Should().BeOfType<InitialAdminViewModel>();
    }

    [Fact]
    public async Task SetupAdmin_Post_WithNoSetupKey_ReturnsNotFound()
    {
        // Arrange
        _mockConfiguration.Setup(c => c["Bootstrap:SetupKey"]).Returns((string?)null);
        var model = new InitialAdminViewModel { Email = "admin@test.com", Password = "Password123!", SetupKey = "key" };

        // Act
        var result = await _controller.SetupAdmin(model);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task SetupAdmin_Post_WithInvalidModel_ReturnsViewWithModel()
    {
        // Arrange
        _mockConfiguration.Setup(c => c["Bootstrap:SetupKey"]).Returns("valid-key");
        var model = new InitialAdminViewModel { Email = "admin@test.com", Password = "Password123!", SetupKey = "key" };
        _controller.ModelState.AddModelError("Email", "Required");

        // Act
        var result = await _controller.SetupAdmin(model);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        viewResult.Model.Should().Be(model);
    }

    [Fact]
    public async Task SetupAdmin_Post_WithInvalidSetupKey_ReturnsViewWithError()
    {
        // Arrange
        _mockConfiguration.Setup(c => c["Bootstrap:SetupKey"]).Returns("valid-key");
        var model = new InitialAdminViewModel { Email = "admin@test.com", Password = "Password123!", SetupKey = "wrong-key" };

        // Act
        var result = await _controller.SetupAdmin(model);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        _controller.ModelState[nameof(model.SetupKey)]!.Errors.Should().ContainSingle(e => e.ErrorMessage.Contains("không hợp lệ"));
    }

    [Fact]
    public async Task SetupAdmin_Post_WithUsersAlreadyExist_ReturnsNotFound()
    {
        // Arrange
        _mockConfiguration.Setup(c => c["Bootstrap:SetupKey"]).Returns("valid-key");
        var model = new InitialAdminViewModel { Email = "admin@test.com", Password = "Password123!", SetupKey = "valid-key" };

        _mockUserManager.Setup(u => u.Users.AnyAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act
        var result = await _controller.SetupAdmin(model);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task SetupAdmin_Post_WithValidData_CreatesAdminAndRedirects()
    {
        // Arrange
        _mockConfiguration.Setup(c => c["Bootstrap:SetupKey"]).Returns("valid-key");
        var model = new InitialAdminViewModel { Email = "admin@test.com", Password = "Password123!", SetupKey = "valid-key" };

        _mockUserManager.Setup(u => u.Users.AnyAsync(It.IsAny<CancellationToken>())).ReturnsAsync(false);
        _mockRoleManager.Setup(r => r.FindByNameAsync(AppRoles.Admin)).ReturnsAsync((IdentityRole?)null);
        _mockRoleManager.Setup(r => r.CreateAsync(It.IsAny<IdentityRole>())).ReturnsAsync(IdentityResult.Success);
        _mockRoleManager.Setup(r => r.FindByNameAsync(AppRoles.CheckIn)).ReturnsAsync((IdentityRole?)null);
        _mockRoleManager.Setup(r => r.CreateAsync(It.IsAny<IdentityRole>())).ReturnsAsync(IdentityResult.Success);
        _mockUserManager.Setup(u => u.CreateAsync(It.IsAny<IdentityUser>(), model.Password)).ReturnsAsync(IdentityResult.Success);
        _mockUserManager.Setup(u => u.AddToRoleAsync(It.IsAny<IdentityUser>(), AppRoles.Admin)).ReturnsAsync(IdentityResult.Success);

        var mockTransaction = Mock.Of<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction>();
        _mockAuthContext.Setup(c => c.Database.BeginTransactionAsync(It.IsAny<System.Data.IsolationLevel>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockTransaction);

        // Act
        var result = await _controller.SetupAdmin(model);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Index");
        redirectResult.ControllerName.Should().Be("Events");

        _mockRoleManager.Verify(r => r.CreateAsync(It.Is<IdentityRole>(r => r.Name == AppRoles.Admin)), Times.Once);
        _mockRoleManager.Verify(r => r.CreateAsync(It.Is<IdentityRole>(r => r.Name == AppRoles.CheckIn)), Times.Once);
        _mockUserManager.Verify(u => u.CreateAsync(It.Is<IdentityUser>(u => u.Email == model.Email), model.Password), Times.Once);
        _mockUserManager.Verify(u => u.AddToRoleAsync(It.IsAny<IdentityUser>(), AppRoles.Admin), Times.Once);
        _mockSignInManager.Verify(s => s.SignInAsync(It.IsAny<IdentityUser>(), false), Times.Once);
    }

    [Fact]
    public async Task SetupAdmin_Post_RoleCreationFails_RollsBackTransaction()
    {
        // Arrange
        _mockConfiguration.Setup(c => c["Bootstrap:SetupKey"]).Returns("valid-key");
        var model = new InitialAdminViewModel { Email = "admin@test.com", Password = "Password123!", SetupKey = "valid-key" };

        _mockUserManager.Setup(u => u.Users.AnyAsync(It.IsAny<CancellationToken>())).ReturnsAsync(false);
        _mockRoleManager.Setup(r => r.FindByNameAsync(AppRoles.Admin)).ReturnsAsync((IdentityRole?)null);
        _mockRoleManager.Setup(r => r.CreateAsync(It.IsAny<IdentityRole>())).ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Role exists" }));

        var mockTransaction = new Mock<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction>();
        _mockAuthContext.Setup(c => c.Database.BeginTransactionAsync(It.IsAny<System.Data.IsolationLevel>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockTransaction.Object);

        // Act
        var result = await _controller.SetupAdmin(model);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        mockTransaction.Verify(t => t.RollbackAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region ChangeInitialPassword Tests

    [Fact]
    public async Task ChangeInitialPassword_Get_WithoutMustChangePasswordClaim_RedirectsBasedOnRole()
    {
        // Arrange - Student
        _mockUserManager.Setup(u => u.GetUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(new IdentityUser());
        _mockUserManager.Setup(u => u.GetClaimsAsync(It.IsAny<IdentityUser>())).ReturnsAsync(new List<Claim>());
        _mockSignInManager.Setup(s => s.IsSignedIn(It.IsAny<ClaimsPrincipal>())).Returns(true);

        // Use a student user
        var studentUser = CreateTestUser("student", "student@test.com", AppRoles.Student);
        _controller.ControllerContext = CreateControllerContext(studentUser);

        // Act
        var result = await _controller.ChangeInitialPassword();

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("MyEvents");
        redirectResult.ControllerName.Should().Be("Attendee");
    }

    [Fact]
    public async Task ChangeInitialPassword_Get_WithMustChangePasswordClaim_ReturnsViewWithModel()
    {
        // Arrange
        var user = new IdentityUser { Id = "user-id", UserName = "test@test.com" };
        var claims = new List<Claim> { new Claim(AppRoles.MustChangePasswordClaim, "true") };

        _mockUserManager.Setup(u => u.GetUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.GetClaimsAsync(user)).ReturnsAsync(claims);

        // Act
        var result = await _controller.ChangeInitialPassword();

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        viewResult.Model.Should().BeOfType<ChangeInitialPasswordViewModel>();
    }

    [Fact]
    public async Task ChangeInitialPassword_Post_WithoutMustChangePasswordClaim_RedirectsBasedOnRole()
    {
        // Arrange
        var user = new IdentityUser { Id = "user-id" };
        _mockUserManager.Setup(u => u.GetUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.GetClaimsAsync(user)).ReturnsAsync(new List<Claim>());

        var model = new ChangeInitialPasswordViewModel { CurrentPassword = "old", NewPassword = "new" };
        var studentUser = CreateTestUser("student", "student@test.com", AppRoles.Student);
        _controller.ControllerContext = CreateControllerContext(studentUser);

        // Act
        var result = await _controller.ChangeInitialPassword(model);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("MyEvents");
    }

    [Fact]
    public async Task ChangeInitialPassword_Post_WithInvalidModel_ReturnsViewWithModel()
    {
        // Arrange
        var user = new IdentityUser { Id = "user-id" };
        var claims = new List<Claim> { new Claim(AppRoles.MustChangePasswordClaim, "true") };
        _mockUserManager.Setup(u => u.GetUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.GetClaimsAsync(user)).ReturnsAsync(claims);

        var model = new ChangeInitialPasswordViewModel { CurrentPassword = "old", NewPassword = "new" };
        _controller.ModelState.AddModelError("NewPassword", "Required");

        // Act
        var result = await _controller.ChangeInitialPassword(model);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        viewResult.Model.Should().Be(model);
    }

    [Fact]
    public async Task ChangeInitialPassword_Post_UserNotFound_SignsOutAndRedirectsToLogin()
    {
        // Arrange
        var claims = new List<Claim> { new Claim(AppRoles.MustChangePasswordClaim, "true") };
        _mockUserManager.Setup(u => u.GetUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync((IdentityUser?)null);
        _mockUserManager.Setup(u => u.GetClaimsAsync(It.IsAny<IdentityUser>())).ReturnsAsync(claims);

        var model = new ChangeInitialPasswordViewModel { CurrentPassword = "old", NewPassword = "new" };

        // Act
        var result = await _controller.ChangeInitialPassword(model);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Login");
        _mockSignInManager.Verify(s => s.SignOutAsync(), Times.Once);
    }

    [Fact]
    public async Task ChangeInitialPassword_Post_ChangePasswordFails_ReturnsViewWithErrors()
    {
        // Arrange
        var user = new IdentityUser { Id = "user-id" };
        var claims = new List<Claim> { new Claim(AppRoles.MustChangePasswordClaim, "true") };
        _mockUserManager.Setup(u => u.GetUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.GetClaimsAsync(user)).ReturnsAsync(claims);
        _mockUserManager.Setup(u => u.ChangePasswordAsync(user, "old", "new")).ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Wrong password" }));

        var model = new ChangeInitialPasswordViewModel { CurrentPassword = "old", NewPassword = "new" };

        // Act
        var result = await _controller.ChangeInitialPassword(model);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        _controller.ModelState[string.Empty]!.Errors.Should().ContainSingle(e => e.ErrorMessage.Contains("Wrong password"));
    }

    [Fact]
    public async Task ChangeInitialPassword_Post_ChangePasswordSucceeds_RemovesClaimAndRedirects()
    {
        // Arrange
        var user = new IdentityUser { Id = "user-id" };
        var passwordClaim = new Claim(AppRoles.MustChangePasswordClaim, "true");
        var claims = new List<Claim> { passwordClaim };
        _mockUserManager.Setup(u => u.GetUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.GetClaimsAsync(user)).ReturnsAsync(claims);
        _mockUserManager.Setup(u => u.ChangePasswordAsync(user, "old", "new")).ReturnsAsync(IdentityResult.Success);
        _mockUserManager.Setup(u => u.RemoveClaimAsync(user, passwordClaim)).ReturnsAsync(IdentityResult.Success);

        var model = new ChangeInitialPasswordViewModel { CurrentPassword = "old", NewPassword = "new" };

        // Act
        var result = await _controller.ChangeInitialPassword(model);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("MyEvents");
        redirectResult.ControllerName.Should().Be("Attendee");
        _mockUserManager.Verify(u => u.RemoveClaimAsync(user, passwordClaim), Times.Once);
        _mockSignInManager.Verify(s => s.RefreshSignInAsync(user), Times.Once);
        _controller.TempData["PasswordChanged"]?.ToString().Should().Be("True");
    }

    [Fact]
    public async Task ChangeInitialPassword_Post_RemoveClaimFails_ReturnsViewWithErrors()
    {
        // Arrange
        var user = new IdentityUser { Id = "user-id" };
        var passwordClaim = new Claim(AppRoles.MustChangePasswordClaim, "true");
        var claims = new List<Claim> { passwordClaim };
        _mockUserManager.Setup(u => u.GetUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.GetClaimsAsync(user)).ReturnsAsync(claims);
        _mockUserManager.Setup(u => u.ChangePasswordAsync(user, "old", "new")).ReturnsAsync(IdentityResult.Success);
        _mockUserManager.Setup(u => u.RemoveClaimAsync(user, passwordClaim)).ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Failed to remove claim" }));

        var model = new ChangeInitialPasswordViewModel { CurrentPassword = "old", NewPassword = "new" };

        // Act
        var result = await _controller.ChangeInitialPassword(model);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        _controller.ModelState[string.Empty]!.Errors.Should().ContainSingle(e => e.ErrorMessage.Contains("Failed to remove claim"));
    }

    #endregion

    #region Logout Tests

    [Fact]
    public async Task Logout_SignsOutAndRedirectsToHome()
    {
        // Act
        var result = await _controller.Logout();

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Index");
        redirectResult.ControllerName.Should().Be("Home");
        _mockSignInManager.Verify(s => s.SignOutAsync(), Times.Once);
    }

    #endregion

    #region AccessDenied Tests

    [Fact]
    public void AccessDenied_ReturnsView()
    {
        // Act
        var result = _controller.AccessDenied();

        // Assert
        Assert.IsType<ViewResult>(result);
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

    private static Mock<SignInManager<IdentityUser>> MockSignInManager(UserManager<IdentityUser> userManager)
    {
        var contextAccessor = new Mock<Microsoft.AspNetCore.Http.IHttpContextAccessor>();
        var claimsFactory = new Mock<IUserClaimsPrincipalFactory<IdentityUser>>();
        var mock = new Mock<SignInManager<IdentityUser>>(
            userManager, contextAccessor.Object, claimsFactory.Object, null!, null!, null!, null!);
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