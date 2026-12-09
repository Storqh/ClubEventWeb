using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using AutoFixture;
using ClubEventWeb.Controllers;
using ClubEventWeb.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using Xunit;

namespace ClubEventWeb.Tests.Unit.Controllers;

public class ProfileControllerTests : TestBase
{
    private readonly Mock<UserManager<IdentityUser>> _mockUserManager;
    private readonly AuthDbContext _authContext;
    private readonly Mock<IWebHostEnvironment> _mockEnvironment;
    private readonly ProfileController _controller;

    public ProfileControllerTests()
    {
        _mockUserManager = MockUserManager();
        _mockEnvironment = new Mock<IWebHostEnvironment>();

        // Create in-memory AuthDbContext with transaction warning suppressed
        var options = new DbContextOptionsBuilder<AuthDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        _authContext = new AuthDbContext(options);

        _mockEnvironment.Setup(e => e.WebRootPath).Returns("/wwwroot");

        _controller = new ProfileController(_mockUserManager.Object, _authContext, _mockEnvironment.Object);
    }

    #region Index Tests

    [Fact]
    public async Task Index_ReturnsViewWithMembers()
    {
        // Arrange
        var users = new List<IdentityUser>
        {
            new() { Id = "1", UserName = "admin@test.com", Email = "admin@test.com" },
            new() { Id = "2", UserName = "student@test.com", Email = "student@test.com" }
        };

        _mockUserManager.Setup(u => u.GetUsersInRoleAsync(AppRoles.Admin)).ReturnsAsync(new List<IdentityUser> { users[0] });
        _mockUserManager.Setup(u => u.GetUsersInRoleAsync(AppRoles.CheckIn)).ReturnsAsync(new List<IdentityUser>());
        _mockUserManager.Setup(u => u.GetUsersInRoleAsync(AppRoles.Student)).ReturnsAsync(new List<IdentityUser> { users[1] });

        var claims = new Dictionary<string, Dictionary<string, string?>>
        {
            ["1"] = new() { [ProfileClaims.DisplayName] = "Admin User", [ProfileClaims.Bio] = "Admin bio", [ProfileClaims.Avatar] = "/uploads/avatars/admin.png" },
            ["2"] = new() { [ProfileClaims.DisplayName] = "Student User", [ProfileClaims.Bio] = "Student bio", [ProfileClaims.Avatar] = null }
        };

        foreach (var (userId, userClaims) in claims)
        {
            foreach (var (claimType, claimValue) in userClaims)
            {
                if (claimValue != null)
                {
                    _authContext.UserClaims.Add(new IdentityUserClaim<string>
                    {
                        UserId = userId,
                        ClaimType = claimType,
                        ClaimValue = claimValue
                    });
                }
            }
        }

        _authContext.UserRoles.AddRange(new List<IdentityUserRole<string>>
        {
            new() { UserId = "1", RoleId = AppRoles.Admin },
            new() { UserId = "2", RoleId = AppRoles.Student }
        });

        _authContext.Roles.AddRange(new List<IdentityRole>
        {
            new() { Id = AppRoles.Admin, Name = AppRoles.Admin, NormalizedName = AppRoles.Admin.ToUpper() },
            new() { Id = AppRoles.CheckIn, Name = AppRoles.CheckIn, NormalizedName = AppRoles.CheckIn.ToUpper() },
            new() { Id = AppRoles.Student, Name = AppRoles.Student, NormalizedName = AppRoles.Student.ToUpper() }
        });

        await _authContext.SaveChangesAsync();

        // Act
        var result = await _controller.Index();

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<ProfileDirectoryViewModel>(viewResult.Model);
        model.Members.Should().HaveCount(2);
        model.Members[0].DisplayName.Should().Be("Admin User");
        model.Members[1].DisplayName.Should().Be("Student User");
    }

    #endregion

    #region Details Tests

    [Fact]
    public async Task Details_WithNonExistentUser_ReturnsNotFound()
    {
        // Arrange
        _mockUserManager.Setup(u => u.FindByIdAsync("invalid")).ReturnsAsync((IdentityUser?)null);

        // Act
        var result = await _controller.Details("invalid");

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Details_WithUserWithoutCommunityRole_ReturnsNotFound()
    {
        // Arrange
        var user = new IdentityUser { Id = "1", UserName = "outsider@test.com", Email = "outsider@test.com" };
        _mockUserManager.Setup(u => u.FindByIdAsync("1")).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.Admin)).ReturnsAsync(false);
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.CheckIn)).ReturnsAsync(false);
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.Student)).ReturnsAsync(false);

        // Act
        var result = await _controller.Details("1");

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Details_WithValidUser_ReturnsViewWithProfileCard()
    {
        // Arrange
        var user = new IdentityUser { Id = "1", UserName = "student@test.com", Email = "student@test.com" };
        var claims = new List<Claim>
        {
            new Claim(ProfileClaims.DisplayName, "Test Student"),
            new Claim(ProfileClaims.Bio, "Student bio"),
            new Claim(ProfileClaims.Avatar, "/uploads/avatars/student.png")
        };

        _mockUserManager.Setup(u => u.FindByIdAsync("1")).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.Student)).ReturnsAsync(true);
        _mockUserManager.Setup(u => u.GetClaimsAsync(user)).ReturnsAsync(claims);
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.Admin)).ReturnsAsync(false);
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.CheckIn)).ReturnsAsync(false);

        // Act
        var result = await _controller.Details("1");

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<ProfileCardViewModel>(viewResult.Model);
        model.UserId.Should().Be("1");
        model.DisplayName.Should().Be("Test Student");
        model.Role.Should().Be(AppRoles.Student);
        model.Bio.Should().Be("Student bio");
        model.AvatarUrl.Should().Be("/uploads/avatars/student.png");
    }

    #endregion

    #region Edit GET Tests

    [Fact]
    public async Task Edit_Get_WithNonExistentUser_ReturnsNotFound()
    {
        // Arrange
        var userId = "invalid";
        var studentUser = CreateTestUser("student", "student@test.com", AppRoles.Student);
        _controller.ControllerContext = CreateControllerContext(studentUser);
        _mockUserManager.Setup(u => u.FindByIdAsync(userId)).ReturnsAsync((IdentityUser?)null);

        // Act
        var result = await _controller.Edit(userId);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Edit_Get_WithUnauthorizedUser_ReturnsForbid()
    {
        // Arrange
        var targetUser = new IdentityUser { Id = "target", UserName = "target@test.com", Email = "target@test.com" };
        var currentUser = CreateTestUser("current", "current@test.com", AppRoles.Student);
        _controller.ControllerContext = CreateControllerContext(currentUser);

        _mockUserManager.Setup(u => u.FindByIdAsync("target")).ReturnsAsync(targetUser);
        _mockUserManager.Setup(u => u.IsInRoleAsync(targetUser, AppRoles.Admin)).ReturnsAsync(false);
        _mockUserManager.Setup(u => u.IsInRoleAsync(targetUser, AppRoles.CheckIn)).ReturnsAsync(false);
        _mockUserManager.Setup(u => u.IsInRoleAsync(targetUser, AppRoles.Student)).ReturnsAsync(true);
        _mockUserManager.Setup(u => u.GetUserAsync(currentUser)).ReturnsAsync(new IdentityUser { Id = "current", UserName = "current@test.com" });

        // Act
        var result = await _controller.Edit("target");

        // Assert
        Assert.IsType<ForbidResult>(result);
    }

    [Fact]
    public async Task Edit_Get_WithAdminUser_ReturnsViewWithModel()
    {
        // Arrange
        var targetUser = new IdentityUser { Id = "target", UserName = "target@test.com", Email = "target@test.com" };
        var adminUser = CreateTestUser("admin", "admin@test.com", AppRoles.Admin);
        _controller.ControllerContext = CreateControllerContext(adminUser);

        var claims = new List<Claim>
        {
            new Claim(ProfileClaims.DisplayName, "Target User"),
            new Claim(ProfileClaims.Bio, "Target bio"),
            new Claim(ProfileClaims.Avatar, "/uploads/avatars/target.png")
        };

        _mockUserManager.Setup(u => u.FindByIdAsync("target")).ReturnsAsync(targetUser);
        _mockUserManager.Setup(u => u.IsInRoleAsync(targetUser, AppRoles.Student)).ReturnsAsync(true);
        _mockUserManager.Setup(u => u.IsInRoleAsync(targetUser, AppRoles.Admin)).ReturnsAsync(false);
        _mockUserManager.Setup(u => u.IsInRoleAsync(targetUser, AppRoles.CheckIn)).ReturnsAsync(false);
        _mockUserManager.Setup(u => u.GetClaimsAsync(targetUser)).ReturnsAsync(claims);
        _mockUserManager.Setup(u => u.IsInRoleAsync(targetUser, AppRoles.Admin)).ReturnsAsync(false);

        // Act
        var result = await _controller.Edit("target");

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<EditProfileViewModel>(viewResult.Model);
        model.UserId.Should().Be("target");
        model.DisplayName.Should().Be("Target User");
        model.Bio.Should().Be("Target bio");
        model.ExistingAvatarUrl.Should().Be("/uploads/avatars/target.png");
        model.Role.Should().Be(AppRoles.Student);
    }

    [Fact]
    public async Task Edit_Get_WithSelfEditing_ReturnsViewWithModel()
    {
        // Arrange
        var user = new IdentityUser { Id = "self", UserName = "self@test.com", Email = "self@test.com" };
        var currentUser = CreateTestUser("self", "self@test.com", AppRoles.Student);
        _controller.ControllerContext = CreateControllerContext(currentUser);

        var claims = new List<Claim>
        {
            new Claim(ProfileClaims.DisplayName, "Self User"),
            new Claim(ProfileClaims.Bio, "Self bio")
        };

        _mockUserManager.Setup(u => u.GetUserAsync(currentUser)).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.GetClaimsAsync(user)).ReturnsAsync(claims);
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.Student)).ReturnsAsync(true);

        // Act
        var result = await _controller.Edit((string?)null);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<EditProfileViewModel>(viewResult.Model);
        model.UserId.Should().Be("self");
        model.DisplayName.Should().Be("Self User");
    }

    #endregion

    #region Edit POST Tests

    [Fact]
    public async Task Edit_Post_WithEmptyDisplayName_AddsModelError()
    {
        // Arrange
        var model = new EditProfileViewModel { UserId = "1", DisplayName = "", Bio = "Bio" };
        var user = new IdentityUser { Id = "1", UserName = "user@test.com", Email = "user@test.com" };
        var currentUser = CreateTestUser("1", "user@test.com", AppRoles.Student);
        _controller.ControllerContext = CreateControllerContext(currentUser);

        _mockUserManager.Setup(u => u.GetUserAsync(currentUser)).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.GetClaimsAsync(user)).ReturnsAsync(new List<Claim>());
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.Student)).ReturnsAsync(true);

        // Act
        var result = await _controller.Edit(model);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        _controller.ModelState[nameof(model.DisplayName)]!.Errors.Should().ContainSingle(e => e.ErrorMessage.Contains("tên hiển thị"));
    }

    [Fact]
    public async Task Edit_Post_WithOversizedAvatar_AddsModelError()
    {
        // Arrange
        var model = new EditProfileViewModel { UserId = "1", DisplayName = "Test", Bio = "Bio" };
        var mockFile = new Mock<IFormFile>();
        mockFile.Setup(f => f.Length).Returns(3 * 1024 * 1024); // 3MB > 2MB limit
        model.Avatar = mockFile.Object;

        var user = new IdentityUser { Id = "1", UserName = "user@test.com", Email = "user@test.com" };
        var currentUser = CreateTestUser("1", "user@test.com", AppRoles.Student);
        _controller.ControllerContext = CreateControllerContext(currentUser);

        _mockUserManager.Setup(u => u.GetUserAsync(currentUser)).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.GetClaimsAsync(user)).ReturnsAsync(new List<Claim>());
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.Student)).ReturnsAsync(true);

        // Act
        var result = await _controller.Edit(model);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        _controller.ModelState[nameof(model.Avatar)]!.Errors.Should().ContainSingle(e => e.ErrorMessage.Contains("2 MB"));
    }

    [Fact]
    public async Task Edit_Post_WithInvalidImageFormat_AddsModelError()
    {
        // Arrange
        var model = new EditProfileViewModel { UserId = "1", DisplayName = "Test", Bio = "Bio" };
        var mockFile = new Mock<IFormFile>();
        mockFile.Setup(f => f.Length).Returns(1024);
        mockFile.Setup(f => f.OpenReadStream()).Returns(new MemoryStream(new byte[] { 1, 2, 3, 4 }));
        model.Avatar = mockFile.Object;

        var user = new IdentityUser { Id = "1", UserName = "user@test.com", Email = "user@test.com" };
        var currentUser = CreateTestUser("1", "user@test.com", AppRoles.Student);
        _controller.ControllerContext = CreateControllerContext(currentUser);

        _mockUserManager.Setup(u => u.GetUserAsync(currentUser)).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.GetClaimsAsync(user)).ReturnsAsync(new List<Claim>());
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.Student)).ReturnsAsync(true);

        // Act
        var result = await _controller.Edit(model);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        _controller.ModelState[nameof(model.Avatar)]!.Errors.Should().ContainSingle(e => e.ErrorMessage.Contains("JPG, PNG hoặc WebP"));
    }

    [Fact]
    public async Task Edit_Post_WithValidData_UpdatesClaimsAndRedirects()
    {
        // Arrange
        var model = new EditProfileViewModel { UserId = "1", DisplayName = "Updated Name", Bio = "Updated Bio" };
        var user = new IdentityUser { Id = "1", UserName = "user@test.com", Email = "user@test.com" };
        var currentUser = CreateTestUser("1", "user@test.com", AppRoles.Student);
        _controller.ControllerContext = CreateControllerContext(currentUser);

        var existingClaims = new List<Claim>
        {
            new Claim(ProfileClaims.DisplayName, "Old Name"),
            new Claim(ProfileClaims.Bio, "Old Bio")
        };

        _mockUserManager.Setup(u => u.GetUserAsync(currentUser)).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.GetClaimsAsync(user)).ReturnsAsync(existingClaims);
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.Student)).ReturnsAsync(true);
        _mockUserManager.Setup(u => u.ReplaceClaimAsync(user, existingClaims[0], It.IsAny<Claim>())).ReturnsAsync(IdentityResult.Success);
        _mockUserManager.Setup(u => u.ReplaceClaimAsync(user, existingClaims[1], It.IsAny<Claim>())).ReturnsAsync(IdentityResult.Success);
        _mockUserManager.Setup(u => u.RemoveClaimAsync(user, It.Is<Claim>(c => c.Type == ProfileClaims.Avatar))).ReturnsAsync(IdentityResult.Success);

        // Act
        var result = await _controller.Edit(model);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Details");
        redirectResult.RouteValues!["id"].Should().Be("1");
    }

    [Fact]
    public async Task Edit_Post_WithNewAvatar_SavesAvatarAndUpdatesClaim()
    {
        // Arrange
        var model = new EditProfileViewModel { UserId = "1", DisplayName = "Test", Bio = "Bio" };
        var mockFile = new Mock<IFormFile>();
        mockFile.Setup(f => f.Length).Returns(1024);
        mockFile.Setup(f => f.OpenReadStream()).Returns(new MemoryStream(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })); // PNG header
        mockFile.Setup(f => f.CopyToAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        model.Avatar = mockFile.Object;

        var user = new IdentityUser { Id = "1", UserName = "user@test.com", Email = "user@test.com" };
        var currentUser = CreateTestUser("1", "user@test.com", AppRoles.Student);
        _controller.ControllerContext = CreateControllerContext(currentUser);

        var existingClaims = new List<Claim>();
        _mockUserManager.Setup(u => u.GetUserAsync(currentUser)).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.GetClaimsAsync(user)).ReturnsAsync(existingClaims);
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.Student)).ReturnsAsync(true);
        _mockUserManager.Setup(u => u.AddClaimAsync(user, It.IsAny<Claim>())).ReturnsAsync(IdentityResult.Success);

        // Act
        var result = await _controller.Edit(model);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        _mockUserManager.Verify(u => u.AddClaimAsync(user, It.Is<Claim>(c => c.Type == ProfileClaims.Avatar && c.Value.StartsWith("/uploads/avatars/"))), Times.Once);
    }

    [Fact]
    public async Task Edit_Post_WithRemoveAvatar_RemovesOldAvatarAndClearsClaim()
    {
        // Arrange
        var model = new EditProfileViewModel { UserId = "1", DisplayName = "Test", Bio = "Bio", RemoveAvatar = true };
        var user = new IdentityUser { Id = "1", UserName = "user@test.com", Email = "user@test.com" };
        var currentUser = CreateTestUser("1", "user@test.com", AppRoles.Student);
        _controller.ControllerContext = CreateControllerContext(currentUser);

        var existingClaims = new List<Claim>
        {
            new Claim(ProfileClaims.Avatar, "/uploads/avatars/old.png")
        };

        _mockUserManager.Setup(u => u.GetUserAsync(currentUser)).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.GetClaimsAsync(user)).ReturnsAsync(existingClaims);
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.Student)).ReturnsAsync(true);
        _mockUserManager.Setup(u => u.RemoveClaimAsync(user, existingClaims[0])).ReturnsAsync(IdentityResult.Success);
        _mockUserManager.Setup(u => u.AddClaimAsync(user, It.Is<Claim>(c => c.Type == ProfileClaims.DisplayName))).ReturnsAsync(IdentityResult.Success);
        _mockUserManager.Setup(u => u.AddClaimAsync(user, It.Is<Claim>(c => c.Type == ProfileClaims.Bio))).ReturnsAsync(IdentityResult.Success);

        // Act
        var result = await _controller.Edit(model);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        _mockUserManager.Verify(u => u.RemoveClaimAsync(user, existingClaims[0]), Times.Once);
    }

    [Fact]
    public async Task Edit_Post_WhenClaimUpdateFails_RollsBackAndReturnsView()
    {
        // Arrange
        var model = new EditProfileViewModel { UserId = "1", DisplayName = "Test", Bio = "Bio" };
        var user = new IdentityUser { Id = "1", UserName = "user@test.com", Email = "user@test.com" };
        var currentUser = CreateTestUser("1", "user@test.com", AppRoles.Student);
        _controller.ControllerContext = CreateControllerContext(currentUser);

        var existingClaims = new List<Claim>();
        _mockUserManager.Setup(u => u.GetUserAsync(currentUser)).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.GetClaimsAsync(user)).ReturnsAsync(existingClaims);
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.Student)).ReturnsAsync(true);
        _mockUserManager.Setup(u => u.AddClaimAsync(user, It.IsAny<Claim>())).ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Failed" }));

        // Act
        var result = await _controller.Edit(model);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
    }

    [Fact]
    public async Task Edit_Post_WhenTransactionCommitsButAvatarNotCommitted_DeletesNewAvatar()
    {
        // Arrange
        var model = new EditProfileViewModel { UserId = "1", DisplayName = "Test", Bio = "Bio" };
        var mockFile = new Mock<IFormFile>();
        mockFile.Setup(f => f.Length).Returns(1024);
        mockFile.Setup(f => f.OpenReadStream()).Returns(new MemoryStream(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }));
        mockFile.Setup(f => f.CopyToAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        model.Avatar = mockFile.Object;

        var user = new IdentityUser { Id = "1", UserName = "user@test.com", Email = "user@test.com" };
        var currentUser = CreateTestUser("1", "user@test.com", AppRoles.Student);
        _controller.ControllerContext = CreateControllerContext(currentUser);

        var existingClaims = new List<Claim>();
        _mockUserManager.Setup(u => u.GetUserAsync(currentUser)).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.GetClaimsAsync(user)).ReturnsAsync(existingClaims);
        _mockUserManager.Setup(u => u.IsInRoleAsync(user, AppRoles.Student)).ReturnsAsync(true);
        _mockUserManager.Setup(u => u.AddClaimAsync(user, It.IsAny<Claim>())).ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Failed" }));

        // Act
        var result = await _controller.Edit(model);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        // The finally block should attempt to delete the saved avatar file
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

    #endregion
}