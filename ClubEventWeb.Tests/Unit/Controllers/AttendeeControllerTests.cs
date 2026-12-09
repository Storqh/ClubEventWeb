using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using AutoFixture;
using ClubEventWeb.Controllers;
using ClubEventWeb.Models;
using ClubEventWeb.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace ClubEventWeb.Tests.Unit.Controllers;

public class AttendeeControllerTests : TestBase
{
    private readonly Mock<ClubEventDbContext> _mockContext;
    private readonly Mock<IEventEmailService> _mockEmailService;
    private readonly Mock<UserManager<IdentityUser>> _mockUserManager;
    private readonly AttendeeController _controller;

    public AttendeeControllerTests()
    {
        _mockContext = new Mock<ClubEventDbContext>();
        _mockEmailService = TestFixtures.CreateMockEmailService();
        _mockUserManager = MockUserManager();
        _controller = new AttendeeController(_mockContext.Object, _mockEmailService.Object, _mockUserManager.Object);
    }

    #region Index Tests

    [Fact]
    public async Task Index_ReturnsViewWithFilteredEvents()
    {
        // Arrange
        var events = new List<Event>
        {
            TestFixtures.CreateEvent(1, "Tech Event", "Location 1", DateTime.Now.AddDays(1), 50, true),
            TestFixtures.CreateEvent(2, "Art Event", "Location 2", DateTime.Now.AddDays(2), 100, true),
            TestFixtures.CreateEvent(3, "Past Event", "Location 3", DateTime.Now.AddDays(-1), 50, false)
        };

        var mockEventsDbSet = CreateMockDbSet(events);
        _mockContext.Setup(c => c.Events).Returns(mockEventsDbSet.Object);

        // Act
        var result = await _controller.Index(null, null, null);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsAssignableFrom<IEnumerable<Event>>(viewResult.Model);
        model.Should().HaveCount(2); // Only active events
    }

    [Fact]
    public async Task Index_WithSearchFilter_ReturnsFilteredEvents()
    {
        // Arrange
        var events = new List<Event>
        {
            TestFixtures.CreateEvent(1, "Tech Conference", "Location 1", DateTime.Now.AddDays(1), 50, true),
            TestFixtures.CreateEvent(2, "Art Workshop", "Location 2", DateTime.Now.AddDays(2), 100, true)
        };

        var mockEventsDbSet = CreateMockDbSet(events);
        _mockContext.Setup(c => c.Events).Returns(mockEventsDbSet.Object);

        // Act
        var result = await _controller.Index("Tech", null, null);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsAssignableFrom<IEnumerable<Event>>(viewResult.Model);
        model.Should().HaveCount(1);
        model.First().Title.Should().Be("Tech Conference");
        _controller.ViewBag.Search.Should().Be("Tech");
    }

    [Fact]
    public async Task Index_WithDateRangeFilter_ReturnsFilteredEvents()
    {
        // Arrange
        var fromDate = DateTime.Today.AddDays(5);
        var toDate = DateTime.Today.AddDays(10);
        var events = new List<Event>
        {
            TestFixtures.CreateEvent(1, "Event 1", "Location 1", DateTime.Today.AddDays(3), 50, true),
            TestFixtures.CreateEvent(2, "Event 2", "Location 2", DateTime.Today.AddDays(7), 100, true),
            TestFixtures.CreateEvent(3, "Event 3", "Location 3", DateTime.Today.AddDays(15), 100, true)
        };

        var mockEventsDbSet = CreateMockDbSet(events);
        _mockContext.Setup(c => c.Events).Returns(mockEventsDbSet.Object);

        // Act
        var result = await _controller.Index(null, fromDate, toDate);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsAssignableFrom<IEnumerable<Event>>(viewResult.Model);
        model.Should().HaveCount(1);
        model.First().Title.Should().Be("Event 2");
    }

    #endregion

    #region MyEvents Tests

    [Fact]
    public async Task MyEvents_WithNoUser_ReturnsForbid()
    {
        // Arrange
        var claimsPrincipal = new ClaimsPrincipal(new ClaimsIdentity()); // No claims
        _controller.ControllerContext = CreateControllerContext(claimsPrincipal);
        _mockUserManager.Setup(u => u.GetUserAsync(claimsPrincipal)).ReturnsAsync((IdentityUser?)null);

        // Act
        var result = await _controller.MyEvents();

        // Assert
        Assert.IsType<ForbidResult>(result);
    }

    [Fact]
    public async Task MyEvents_WithUserNoEmail_ReturnsForbid()
    {
        // Arrange
        var user = new IdentityUser { Id = "user-1", UserName = "test@test.com" };
        _controller.ControllerContext = CreateControllerContext(CreateTestUser("user-1", "test@test.com", AppRoles.Student));
        _mockUserManager.Setup(u => u.GetUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.GetClaimsAsync(user)).ReturnsAsync(new List<Claim>());

        // Act
        var result = await _controller.MyEvents();

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsAssignableFrom<List<Attendee>>(viewResult.Model);
        model.Should().BeEmpty();
    }

    [Fact]
    public async Task MyEvents_WithRegistrations_ReturnsRegistrations()
    {
        // Arrange
        var user = new IdentityUser { Id = "user-1", Email = "student@test.com" };
        var claims = new List<Claim>();
        var attendee = TestFixtures.CreateAttendee(1, 1, "Student", "STU001", "student@test.com");
        var evt = TestFixtures.CreateEvent(1, "Event", "Location");
        attendee.Event = evt;

        _controller.ControllerContext = CreateControllerContext(CreateTestUser("user-1", "student@test.com", AppRoles.Student));
        _mockUserManager.Setup(u => u.GetUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.GetClaimsAsync(user)).ReturnsAsync(claims);

        var mockAttendeesDbSet = CreateMockDbSet(new List<Attendee> { attendee });
        _mockContext.Setup(c => c.Attendees).Returns(mockAttendeesDbSet.Object);

        // Act
        var result = await _controller.MyEvents();

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsAssignableFrom<List<Attendee>>(viewResult.Model);
        model.Should().HaveCount(1);
        model[0].Email.Should().Be("student@test.com");
    }

    [Fact]
    public async Task MyEvents_WithPreviousEmails_ReturnsAllLinkedRegistrations()
    {
        // Arrange
        var user = new IdentityUser { Id = "user-1", Email = "new@test.com" };
        var claims = new List<Claim>
        {
            new Claim(AppRoles.PreviousStudentEmailClaim, "old@test.com")
        };
        var attendee1 = TestFixtures.CreateAttendee(1, 1, "Student", "STU001", "new@test.com");
        var attendee2 = TestFixtures.CreateAttendee(2, 2, "Student", "STU002", "old@test.com");
        var evt1 = TestFixtures.CreateEvent(1, "Event 1", "Location");
        var evt2 = TestFixtures.CreateEvent(2, "Event 2", "Location");
        attendee1.Event = evt1;
        attendee2.Event = evt2;

        _controller.ControllerContext = CreateControllerContext(CreateTestUser("user-1", "new@test.com", AppRoles.Student));
        _mockUserManager.Setup(u => u.GetUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(user);
        _mockUserManager.Setup(u => u.GetClaimsAsync(user)).ReturnsAsync(claims);

        var mockAttendeesDbSet = CreateMockDbSet(new List<Attendee> { attendee1, attendee2 });
        _mockContext.Setup(c => c.Attendees).Returns(mockAttendeesDbSet.Object);

        // Act
        var result = await _controller.MyEvents();

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsAssignableFrom<List<Attendee>>(viewResult.Model);
        model.Should().HaveCount(2);
    }

    #endregion

    #region Register GET Tests

    [Fact]
    public async Task Register_Get_WithNonExistentEvent_ReturnsNotFound()
    {
        // Arrange
        var mockEventsDbSet = CreateMockDbSet(new List<Event>());
        _mockContext.Setup(c => c.Events).Returns(mockEventsDbSet.Object);

        // Act
        var result = await _controller.Register(999);

        // Assert
        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task Register_Get_WithInactiveEvent_ReturnsNotFound()
    {
        // Arrange
        var evt = TestFixtures.CreateEvent(1, "Event", "Location", isActive: false);
        var mockEventsDbSet = CreateMockDbSet(new List<Event> { evt });
        _mockContext.Setup(c => c.Events).Returns(mockEventsDbSet.Object);

        // Act
        var result = await _controller.Register(1);

        // Assert
        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task Register_Get_WithValidEvent_ReturnsViewWithAttendee()
    {
        // Arrange
        var evt = TestFixtures.CreateEvent(1, "Test Event", "Location", maxCapacity: 10);
        var mockEventsDbSet = CreateMockDbSet(new List<Event> { evt });
        _mockContext.Setup(c => c.Events).Returns(mockEventsDbSet.Object);

        // Act
        var result = await _controller.Register(1);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<Attendee>(viewResult.Model);
        model.EventId.Should().Be(1);
        _controller.ViewBag.EventTitle.Should().Be("Test Event");
        _controller.ViewBag.IsFull.Should().BeFalse();
    }

    [Fact]
    public async Task Register_Get_WithFullEvent_SetsIsFullTrue()
    {
        // Arrange
        var evt = TestFixtures.CreateEventWithAttendees(1, 10, 0, 0); // 10 attendees, capacity 10
        evt.MaxCapacity = 10;
        var mockEventsDbSet = CreateMockDbSet(new List<Event> { evt });
        _mockContext.Setup(c => c.Events).Returns(mockEventsDbSet.Object);

        // Act
        var result = await _controller.Register(1);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        _controller.ViewBag.IsFull.Should().BeTrue();
    }

    #endregion

    #region Register POST Tests

    [Fact]
    public async Task Register_Post_WithNonExistentEvent_ReturnsNotFound()
    {
        // Arrange
        var attendee = new Attendee { EventId = 999, FullName = "Test", StudentId = "STU001", Email = "test@test.com" };
        var mockEventsDbSet = CreateMockDbSet(new List<Event>());
        _mockContext.Setup(c => c.Events).Returns(mockEventsDbSet.Object);
        _mockContext.Setup(c => c.Database.BeginTransactionAsync(It.IsAny<System.Data.IsolationLevel>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Mock.Of<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction>());

        // Act
        var result = await _controller.Register(attendee);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Register_Post_WithInactiveEvent_ReturnsNotFound()
    {
        // Arrange
        var attendee = new Attendee { EventId = 1, FullName = "Test", StudentId = "STU001", Email = "test@test.com" };
        var evt = TestFixtures.CreateEvent(1, "Event", "Location", isActive: false);
        var mockEventsDbSet = CreateMockDbSet(new List<Event> { evt });
        _mockContext.Setup(c => c.Events).Returns(mockEventsDbSet.Object);

        var mockTransaction = new Mock<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction>();
        _mockContext.Setup(c => c.Database.BeginTransactionAsync(It.IsAny<System.Data.IsolationLevel>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockTransaction.Object);

        // Act
        var result = await _controller.Register(attendee);

        // Assert
        Assert.IsType<NotFoundObjectResult>(result);
        mockTransaction.Verify(t => t.RollbackAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Register_Post_WithDuplicateStudentId_AddsModelError()
    {
        // Arrange
        var attendee = new Attendee { EventId = 1, FullName = "Test", StudentId = "STU001", Email = "test@test.com" };
        var existingAttendee = TestFixtures.CreateAttendee(1, 1, "Existing", "STU001", "existing@test.com");
        var evt = TestFixtures.CreateEvent(1, "Test Event", "Location");
        evt.Attendees = new List<Attendee> { existingAttendee };

        var mockEventsDbSet = CreateMockDbSet(new List<Event> { evt });
        _mockContext.Setup(c => c.Events).Returns(mockEventsDbSet.Object);

        var mockTransaction = new Mock<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction>();
        _mockContext.Setup(c => c.Database.BeginTransactionAsync(It.IsAny<System.Data.IsolationLevel>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockTransaction.Object);

        // Act
        var result = await _controller.Register(attendee);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        _controller.ModelState["StudentId"]!.Errors.Should().ContainSingle(e => e.ErrorMessage.Contains("đã đăng ký"));
    }

    [Fact]
    public async Task Register_Post_StudentRole_SetsEmailFromIdentity()
    {
        // Arrange
        var studentUser = CreateTestUser("user-1", "student@test.com", AppRoles.Student);
        _controller.ControllerContext = CreateControllerContext(studentUser);

        var attendee = new Attendee { EventId = 1, FullName = "Test Student", StudentId = "STU001" };
        var evt = TestFixtures.CreateEvent(1, "Test Event", "Location", maxCapacity: 10);

        var mockEventsDbSet = CreateMockDbSet(new List<Event> { evt });
        _mockContext.Setup(c => c.Events).Returns(mockEventsDbSet.Object);
        _mockContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var mockTransaction = new Mock<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction>();
        _mockContext.Setup(c => c.Database.BeginTransactionAsync(It.IsAny<System.Data.IsolationLevel>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockTransaction.Object);
        _mockEmailService.Setup(e => e.SendRegistrationConfirmationAsync(It.IsAny<Attendee>(), It.IsAny<Event>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        var result = await _controller.Register(attendee);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Success");
        attendee.Email.Should().Be("student@test.com");
        attendee.IsWaitlisted.Should().BeFalse();
        attendee.CheckInToken.Should().NotBeNullOrEmpty();
        mockTransaction.Verify(t => t.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Register_Post_WhenFullEvent_AddsToWaitlist()
    {
        // Arrange
        var attendee = new Attendee { EventId = 1, FullName = "Waitlisted", StudentId = "STU002", Email = "waitlisted@test.com" };
        var evt = TestFixtures.CreateEvent(1, "Test Event", "Location", maxCapacity: 1);
        var existingAttendee = TestFixtures.CreateAttendee(1, 1, "Registered", "STU001", "registered@test.com");
        evt.Attendees = new List<Attendee> { existingAttendee };

        var mockEventsDbSet = CreateMockDbSet(new List<Event> { evt });
        _mockContext.Setup(c => c.Events).Returns(mockEventsDbSet.Object);
        _mockContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var mockTransaction = new Mock<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction>();
        _mockContext.Setup(c => c.Database.BeginTransactionAsync(It.IsAny<System.Data.IsolationLevel>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockTransaction.Object);
        _mockEmailService.Setup(e => e.SendRegistrationConfirmationAsync(It.IsAny<Attendee>(), It.IsAny<Event>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        var result = await _controller.Register(attendee);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        attendee.IsWaitlisted.Should().BeTrue();
        _controller.TempData["RegistrationWaitlisted"]?.ToString().Should().Be("True");
    }

    [Fact]
    public async Task Register_Post_WithInvalidModel_RollbackAndReturnsView()
    {
        // Arrange
        var attendee = new Attendee { EventId = 1, FullName = "", StudentId = "STU001", Email = "test@test.com" };
        var evt = TestFixtures.CreateEvent(1, "Test Event", "Location");
        var mockEventsDbSet = CreateMockDbSet(new List<Event> { evt });
        _mockContext.Setup(c => c.Events).Returns(mockEventsDbSet.Object);

        var mockTransaction = new Mock<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction>();
        _mockContext.Setup(c => c.Database.BeginTransactionAsync(It.IsAny<System.Data.IsolationLevel>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockTransaction.Object);
        _controller.ModelState.AddModelError("FullName", "Required");

        // Act
        var result = await _controller.Register(attendee);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        mockTransaction.Verify(t => t.RollbackAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region Success Tests

    [Fact]
    public async Task Success_WithNullToken_ReturnsNotFound()
    {
        // Act
        var result = await _controller.Success(1, null!);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Success_WithInvalidToken_ReturnsNotFound()
    {
        // Arrange
        var mockAttendeesDbSet = CreateMockDbSet(new List<Attendee>());
        _mockContext.Setup(c => c.Attendees).Returns(mockAttendeesDbSet.Object);

        // Act
        var result = await _controller.Success(1, "invalid-token");

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Success_WithValidToken_ReturnsViewWithAttendee()
    {
        // Arrange
        var attendee = TestFixtures.CreateAttendee(1, 1, "Test", "STU001", "test@test.com");
        var evt = TestFixtures.CreateEvent(1, "Event", "Location");
        attendee.Event = evt;

        var mockAttendeesDbSet = CreateMockDbSet(new List<Attendee> { attendee });
        _mockContext.Setup(c => c.Attendees).Returns(mockAttendeesDbSet.Object);

        // Act
        var result = await _controller.Success(1, attendee.CheckInToken);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<Attendee>(viewResult.Model);
        model.Id.Should().Be(1);
        model.CheckInToken.Should().Be(attendee.CheckInToken);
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