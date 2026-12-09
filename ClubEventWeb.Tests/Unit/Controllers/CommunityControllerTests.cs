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
using Moq;
using Xunit;

namespace ClubEventWeb.Tests.Unit.Controllers;

public class CommunityControllerTests : TestBase
{
    private readonly ClubEventDbContext _context;
    private readonly AuthDbContext _authContext;
    private readonly Mock<UserManager<IdentityUser>> _mockUserManager;
    private readonly CommunityController _controller;

    public CommunityControllerTests()
    {
        _mockUserManager = MockUserManager();

        // Create in-memory ClubEventDbContext
        var contextOptions = new DbContextOptionsBuilder<ClubEventDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _context = new ClubEventDbContext(contextOptions);

        // Create in-memory AuthDbContext
        var authOptions = new DbContextOptionsBuilder<AuthDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _authContext = new AuthDbContext(authOptions);

        _controller = new CommunityController(_context, _authContext, _mockUserManager.Object);

        // Setup TempData for all tests
        _controller.TempData = new TempDataDictionary(new DefaultHttpContext(), Mock.Of<ITempDataProvider>());
    }

    #region Index Tests

    [Fact]
    public async Task Index_ReturnsViewWithBoardModel()
    {
        // Arrange
        var post1 = TestFixtures.CreateClubPost(1, "Post 1", "Content 1", "test-user", "Author Name");
        var post2 = TestFixtures.CreateClubPost(2, "Post 2", "Content 2", "test-user", "Author Name");
        var comments = new List<ClubPostComment>
        {
            TestFixtures.CreateClubPostComment(1, 1, "Comment 1", "test-user", "Author Name"),
            TestFixtures.CreateClubPostComment(2, 1, "Comment 2", "test-user", "Author Name"),
            TestFixtures.CreateClubPostComment(3, 2, "Comment 3", "test-user", "Author Name")
        };

        await _context.ClubPosts.AddRangeAsync(post1, post2);
        await _context.ClubPostComments.AddRangeAsync(comments);
        await _context.SaveChangesAsync();

        // Setup auth users - ensure role exists and user is assigned to it
        var studentRole = new IdentityRole { Id = AppRoles.Student, Name = AppRoles.Student, NormalizedName = AppRoles.Student.ToUpper() };
        _authContext.Roles.Add(studentRole);

        var author = new IdentityUser { Id = "test-user", UserName = "author@test.com", Email = "author@test.com" };
        _authContext.Users.Add(author);

        _authContext.UserClaims.Add(new IdentityUserClaim<string>
        {
            UserId = "test-user",
            ClaimType = ProfileClaims.DisplayName,
            ClaimValue = "Author Name"
        });
        _authContext.UserRoles.Add(new IdentityUserRole<string> { UserId = "test-user", RoleId = AppRoles.Student });
        await _authContext.SaveChangesAsync();

        // Act
        var result = await _controller.Index(1);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<CommunityBoardViewModel>(viewResult.Model);
        model.Posts.Should().HaveCount(2);
        model.CurrentPage.Should().Be(1);
        model.TotalPages.Should().Be(1);
        model.TotalPosts.Should().Be(2);
    }

    [Fact]
    public async Task Index_WithInvalidPage_ClampsToValidRange()
    {
        // Arrange
        var posts = new List<ClubPost> { TestFixtures.CreateClubPost(1) };
        await _context.ClubPosts.AddRangeAsync(posts);
        await _context.SaveChangesAsync();

        // Act
        var result = await _controller.Index(999);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<CommunityBoardViewModel>(viewResult.Model);
        model.CurrentPage.Should().Be(1); // Clamped to 1
    }

    #endregion

    #region Create Tests

    [Fact]
    public async Task Create_Post_WithInvalidModel_ReturnsIndexViewWithErrors()
    {
        // Arrange
        var model = new CreateClubPostViewModel { Title = "", Content = "" };
        _controller.ModelState.AddModelError("Title", "Required");
        _controller.ControllerContext = CreateControllerContext(CreateTestUser("user", "user@test.com", AppRoles.Student));

        // Act
        var result = await _controller.Create(model);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        viewResult.ViewName.Should().Be("Index");
    }

    [Fact]
    public async Task Create_Post_WithValidModel_CreatesPostAndRedirects()
    {
        // Arrange
        var model = new CreateClubPostViewModel { Title = "New Post", Content = "Post content" };
        _controller.ControllerContext = CreateControllerContext(CreateTestUser("user", "user@test.com", AppRoles.Student));

        // Act
        var result = await _controller.Create(model);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Index");
        var createdPost = await _context.ClubPosts.FirstOrDefaultAsync(p => p.Title == "New Post" && p.Content == "Post content");
        createdPost.Should().NotBeNull();
    }

    #endregion

    #region Edit Tests

    [Fact]
    public async Task Edit_Get_WithNonExistentPost_ReturnsNotFound()
    {
        // Arrange
        _controller.ControllerContext = CreateControllerContext(CreateTestUser("user", "user@test.com", AppRoles.Student));

        // Act
        var result = await _controller.Edit(999);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Edit_Get_WithNonAuthorNonAdmin_ReturnsForbid()
    {
        // Arrange
        var post = TestFixtures.CreateClubPost(1, "Post", "Content", "other-user", "Other User");
        await _context.ClubPosts.AddAsync(post);
        await _context.SaveChangesAsync();

        var currentUser = CreateTestUser("user", "user@test.com", AppRoles.Student);
        _controller.ControllerContext = CreateControllerContext(currentUser);

        // Act
        var result = await _controller.Edit(1);

        // Assert
        Assert.IsType<ForbidResult>(result);
    }

    [Fact]
    public async Task Edit_Get_WithAuthor_ReturnsViewWithModel()
    {
        // Arrange
        var post = TestFixtures.CreateClubPost(1, "Post", "Content", "user", "User Name");
        await _context.ClubPosts.AddAsync(post);
        await _context.SaveChangesAsync();

        var currentUser = CreateTestUser("user", "user@test.com", AppRoles.Student);
        _controller.ControllerContext = CreateControllerContext(currentUser);

        // Act
        var result = await _controller.Edit(1);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<EditClubPostViewModel>(viewResult.Model);
        model.Id.Should().Be(1);
        model.Title.Should().Be("Post");
        model.Content.Should().Be("Content");
    }

    [Fact]
    public async Task Edit_Get_WithAdmin_ReturnsViewWithModel()
    {
        // Arrange
        var post = TestFixtures.CreateClubPost(1, "Post", "Content", "other-user", "Other User");
        await _context.ClubPosts.AddAsync(post);
        await _context.SaveChangesAsync();

        var currentUser = CreateTestUser("admin", "admin@test.com", AppRoles.Admin);
        _controller.ControllerContext = CreateControllerContext(currentUser);

        // Act
        var result = await _controller.Edit(1);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<EditClubPostViewModel>(viewResult.Model);
        model.Id.Should().Be(1);
    }

    [Fact]
    public async Task Edit_Post_WithInvalidModel_ReturnsViewWithErrors()
    {
        // Arrange
        var model = new EditClubPostViewModel { Id = 1, Title = "", Content = "Content" };
        _controller.ModelState.AddModelError("Title", "Required");
        _controller.ControllerContext = CreateControllerContext(CreateTestUser("user", "user@test.com", AppRoles.Student));

        var post = TestFixtures.CreateClubPost(1, "Post", "Content", "user", "User Name");
        await _context.ClubPosts.AddAsync(post);
        await _context.SaveChangesAsync();

        // Act
        var result = await _controller.Edit(model);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var returnedModel = Assert.IsType<EditClubPostViewModel>(viewResult.Model);
        returnedModel.Id.Should().Be(1);
    }

    [Fact]
    public async Task Edit_Post_WithValidModel_UpdatesPostAndRedirects()
    {
        // Arrange
        var model = new EditClubPostViewModel { Id = 1, Title = "Updated Title", Content = "Updated Content" };
        _controller.ControllerContext = CreateControllerContext(CreateTestUser("user", "user@test.com", AppRoles.Student));

        var post = TestFixtures.CreateClubPost(1, "Post", "Content", "user", "User Name");
        await _context.ClubPosts.AddAsync(post);
        await _context.SaveChangesAsync();

        // Act
        var result = await _controller.Edit(model);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Index");
        var updatedPost = await _context.ClubPosts.FindAsync(1);
        updatedPost!.Title.Should().Be("Updated Title");
        updatedPost.Content.Should().Be("Updated Content");
    }

    #endregion

    #region Delete Tests

    [Fact]
    public async Task Delete_WithNonExistentPost_ReturnsNotFound()
    {
        // Arrange
        _controller.ControllerContext = CreateControllerContext(CreateTestUser("user", "user@test.com", AppRoles.Student));

        // Act
        var result = await _controller.Delete(999);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Delete_WithNonAuthorNonAdmin_ReturnsForbid()
    {
        // Arrange
        var post = TestFixtures.CreateClubPost(1, "Post", "Content", "other-user", "Other User");
        await _context.ClubPosts.AddAsync(post);
        await _context.SaveChangesAsync();

        var currentUser = CreateTestUser("user", "user@test.com", AppRoles.Student);
        _controller.ControllerContext = CreateControllerContext(currentUser);

        // Act
        var result = await _controller.Delete(1);

        // Assert
        Assert.IsType<ForbidResult>(result);
    }

    [Fact]
    public async Task Delete_WithAuthor_RemovesPostAndRedirects()
    {
        // Arrange
        var post = TestFixtures.CreateClubPost(1, "Post", "Content", "user", "User Name");
        await _context.ClubPosts.AddAsync(post);
        await _context.SaveChangesAsync();

        var currentUser = CreateTestUser("user", "user@test.com", AppRoles.Student);
        _controller.ControllerContext = CreateControllerContext(currentUser);

        // Act
        var result = await _controller.Delete(1);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Index");
        var deletedPost = await _context.ClubPosts.FindAsync(1);
        deletedPost.Should().BeNull();
    }

    [Fact]
    public async Task Delete_WithAdmin_RemovesPostAndRedirects()
    {
        // Arrange
        var post = TestFixtures.CreateClubPost(1, "Post", "Content", "other-user", "Other User");
        await _context.ClubPosts.AddAsync(post);
        await _context.SaveChangesAsync();

        var currentUser = CreateTestUser("admin", "admin@test.com", AppRoles.Admin);
        _controller.ControllerContext = CreateControllerContext(currentUser);

        // Act
        var result = await _controller.Delete(1);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Index");
        var deletedPost = await _context.ClubPosts.FindAsync(1);
        deletedPost.Should().BeNull();
    }

    #endregion

    #region Comment Tests

    [Fact]
    public async Task CreateComment_WithNonExistentPost_ReturnsNotFound()
    {
        // Arrange
        _controller.ControllerContext = CreateControllerContext(CreateTestUser("user", "user@test.com", AppRoles.Student));

        // Act
        var result = await _controller.CreateComment(999, new CreateClubPostCommentViewModel { Content = "Comment content" }, 1);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task CreateComment_WithEmptyContent_ReturnsBadRequest()
    {
        // Arrange
        var post = TestFixtures.CreateClubPost(1, "Post", "Content");
        await _context.ClubPosts.AddAsync(post);
        await _context.SaveChangesAsync();

        _controller.ControllerContext = CreateControllerContext(CreateTestUser("user", "user@test.com", AppRoles.Student));
        _controller.ModelState.AddModelError("Content", "Required");

        // Act
        var result = await _controller.CreateComment(1, new CreateClubPostCommentViewModel { Content = "" }, 1);

        // Assert - Controller returns RedirectToAction with error message when ModelState is invalid
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Index");
    }

    [Fact]
    public async Task CreateComment_WithValidContent_AddsCommentAndRedirects()
    {
        // Arrange
        var post = TestFixtures.CreateClubPost(1, "Post", "Content");
        await _context.ClubPosts.AddAsync(post);
        await _context.SaveChangesAsync();

        _controller.ControllerContext = CreateControllerContext(CreateTestUser("user", "user@test.com", AppRoles.Student));

        // Act
        var result = await _controller.CreateComment(1, new CreateClubPostCommentViewModel { Content = "New comment" }, 1);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Index");
        var comment = await _context.ClubPostComments.FirstOrDefaultAsync(c => c.Content == "New comment" && c.PostId == 1);
        comment.Should().NotBeNull();
    }

    [Fact]
    public async Task EditComment_WithNonExistentComment_ReturnsNotFound()
    {
        // Arrange
        _controller.ControllerContext = CreateControllerContext(CreateTestUser("user", "user@test.com", AppRoles.Student));

        // Act
        var result = await _controller.EditComment(999, "Content", 1);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task EditComment_WithNonAuthorNonAdmin_ReturnsForbid()
    {
        // Arrange
        var comment = TestFixtures.CreateClubPostComment(1, 1, "Comment", "other-user", "Other User");
        await _context.ClubPostComments.AddAsync(comment);
        await _context.SaveChangesAsync();

        var currentUser = CreateTestUser("user", "user@test.com", AppRoles.Student);
        _controller.ControllerContext = CreateControllerContext(currentUser);

        // Act
        var result = await _controller.EditComment(1, "Updated", 1);

        // Assert
        Assert.IsType<ForbidResult>(result);
    }

    [Fact]
    public async Task EditComment_WithValidData_UpdatesCommentAndRedirects()
    {
        // Arrange
        var comment = TestFixtures.CreateClubPostComment(1, 1, "Comment", "user", "User Name");
        await _context.ClubPostComments.AddAsync(comment);
        await _context.SaveChangesAsync();

        _controller.ControllerContext = CreateControllerContext(CreateTestUser("user", "user@test.com", AppRoles.Student));

        // Act
        var result = await _controller.EditComment(1, "Updated comment", 1);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Index");
        var updatedComment = await _context.ClubPostComments.FindAsync(1);
        updatedComment!.Content.Should().Be("Updated comment");
    }

    [Fact]
    public async Task DeleteComment_WithNonExistentComment_ReturnsNotFound()
    {
        // Arrange
        _controller.ControllerContext = CreateControllerContext(CreateTestUser("user", "user@test.com", AppRoles.Student));

        // Act
        var result = await _controller.DeleteComment(999, 1);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task DeleteComment_WithNonAuthorNonAdmin_ReturnsForbid()
    {
        // Arrange
        var comment = TestFixtures.CreateClubPostComment(1, 1, "Comment", "other-user", "Other User");
        await _context.ClubPostComments.AddAsync(comment);
        await _context.SaveChangesAsync();

        var currentUser = CreateTestUser("user", "user@test.com", AppRoles.Student);
        _controller.ControllerContext = CreateControllerContext(currentUser);

        // Act
        var result = await _controller.DeleteComment(1, 1);

        // Assert
        Assert.IsType<ForbidResult>(result);
    }

    [Fact]
    public async Task DeleteComment_WithAuthor_RemovesCommentAndRedirects()
    {
        // Arrange
        var comment = TestFixtures.CreateClubPostComment(1, 1, "Comment", "user", "User Name");
        await _context.ClubPostComments.AddAsync(comment);
        await _context.SaveChangesAsync();

        _controller.ControllerContext = CreateControllerContext(CreateTestUser("user", "user@test.com", AppRoles.Student));

        // Act
        var result = await _controller.DeleteComment(1, 1);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Index");
        var deletedComment = await _context.ClubPostComments.FindAsync(1);
        deletedComment.Should().BeNull();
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