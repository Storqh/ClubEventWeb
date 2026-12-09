using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AutoFixture;
using ClubEventWeb.Controllers;
using ClubEventWeb.Models;
using ClubEventWeb.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace ClubEventWeb.Tests.Unit.Controllers;

public class EventsControllerTests : TestBase
{
    private readonly Mock<ClubEventDbContext> _mockContext;
    private readonly Mock<IEventEmailService> _mockEmailService;
    private readonly EventsController _controller;

    public EventsControllerTests()
    {
        _mockContext = new Mock<ClubEventDbContext>();
        _mockEmailService = TestFixtures.CreateMockEmailService();
        _controller = new EventsController(_mockContext.Object, _mockEmailService.Object);
        _controller.ControllerContext = CreateControllerContext(CreateTestUser("admin-user", "admin@test.com", AppRoles.Admin, AppRoles.CheckIn));
    }

    #region Index Tests

    [Fact]
    public async Task Index_ReturnsViewWithEventsDashboard()
    {
        // Arrange
        var events = new List<Event>
        {
            TestFixtures.CreateEvent(1, "Event 1", "Location 1", DateTime.Now.AddDays(1), 50, true),
            TestFixtures.CreateEvent(2, "Event 2", "Location 2", DateTime.Now.AddDays(2), 100, false)
        };

        var mockEventsDbSet = CreateMockDbSet(events);
        var mockAttendeesDbSet = CreateMockDbSet(new List<Attendee>
        {
            TestFixtures.CreateAttendee(1, 1, "Attendee 1", "STU001", "a@b.com"),
            TestFixtures.CreateAttendee(2, 1, "Attendee 2", "STU002", "c@d.com", isCheckedIn: true)
        });

        _mockContext.Setup(c => c.Events).Returns(mockEventsDbSet.Object);
        _mockContext.Setup(c => c.Attendees).Returns(mockAttendeesDbSet.Object);

        // Act
        var result = await _controller.Index(null, null, null, null);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<EventsDashboardViewModel>(viewResult.Model);
        model.Events.Should().HaveCount(2);
        model.TotalEvents.Should().Be(2);
        model.ActiveEvents.Should().Be(1);
        model.Registrations.Should().Be(2);
        model.CheckedIn.Should().Be(1);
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
        var mockAttendeesDbSet = CreateMockDbSet(new List<Attendee>());

        _mockContext.Setup(c => c.Events).Returns(mockEventsDbSet.Object);
        _mockContext.Setup(c => c.Attendees).Returns(mockAttendeesDbSet.Object);

        // Act
        var result = await _controller.Index("Tech", null, null, null);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<EventsDashboardViewModel>(viewResult.Model);
        model.Events.Should().HaveCount(1);
        model.Events[0].Title.Should().Be("Tech Conference");
        model.Search.Should().Be("Tech");
    }

    [Fact]
    public async Task Index_WithDateRangeFilter_ReturnsFilteredEvents()
    {
        // Arrange
        var fromDate = DateTime.Today.AddDays(5);
        var toDate = DateTime.Today.AddDays(10);
        var events = new List<Event>
        {
            TestFixtures.CreateEvent(1, "Event 1", "Location 1", DateTime.Today.AddDays(3), 50, true), // Before range
            TestFixtures.CreateEvent(2, "Event 2", "Location 2", DateTime.Today.AddDays(7), 100, true), // In range
            TestFixtures.CreateEvent(3, "Event 3", "Location 3", DateTime.Today.AddDays(15), 100, true) // After range
        };

        var mockEventsDbSet = CreateMockDbSet(events);
        var mockAttendeesDbSet = CreateMockDbSet(new List<Attendee>());

        _mockContext.Setup(c => c.Events).Returns(mockEventsDbSet.Object);
        _mockContext.Setup(c => c.Attendees).Returns(mockAttendeesDbSet.Object);

        // Act
        var result = await _controller.Index(null, fromDate, toDate, null);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<EventsDashboardViewModel>(viewResult.Model);
        model.Events.Should().HaveCount(1);
        model.Events[0].Title.Should().Be("Event 2");
        model.From.Should().Be(fromDate);
        model.To.Should().Be(toDate);
    }

    [Fact]
    public async Task Index_WithStatusActive_ReturnsOnlyActiveEvents()
    {
        // Arrange
        var events = new List<Event>
        {
            TestFixtures.CreateEvent(1, "Active Event", "Location 1", DateTime.Now.AddDays(1), 50, true),
            TestFixtures.CreateEvent(2, "Inactive Event", "Location 2", DateTime.Now.AddDays(2), 100, false)
        };

        var mockEventsDbSet = CreateMockDbSet(events);
        var mockAttendeesDbSet = CreateMockDbSet(new List<Attendee>());

        _mockContext.Setup(c => c.Events).Returns(mockEventsDbSet.Object);
        _mockContext.Setup(c => c.Attendees).Returns(mockAttendeesDbSet.Object);

        // Act
        var result = await _controller.Index(null, null, null, "active");

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<EventsDashboardViewModel>(viewResult.Model);
        model.Events.Should().HaveCount(1);
        model.Events[0].IsActive.Should().BeTrue();
        model.Status.Should().Be("active");
    }

    [Fact]
    public async Task Index_WithStatusClosed_ReturnsOnlyInactiveEvents()
    {
        // Arrange
        var events = new List<Event>
        {
            TestFixtures.CreateEvent(1, "Active Event", "Location 1", DateTime.Now.AddDays(1), 50, true),
            TestFixtures.CreateEvent(2, "Inactive Event", "Location 2", DateTime.Now.AddDays(2), 100, false)
        };

        var mockEventsDbSet = CreateMockDbSet(events);
        var mockAttendeesDbSet = CreateMockDbSet(new List<Attendee>());

        _mockContext.Setup(c => c.Events).Returns(mockEventsDbSet.Object);
        _mockContext.Setup(c => c.Attendees).Returns(mockAttendeesDbSet.Object);

        // Act
        var result = await _controller.Index(null, null, null, "closed");

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<EventsDashboardViewModel>(viewResult.Model);
        model.Events.Should().HaveCount(1);
        model.Events[0].IsActive.Should().BeFalse();
    }

    #endregion

    #region Calendar Tests

    [Fact]
    public async Task Calendar_ReturnsViewWithCalendarModel()
    {
        // Arrange
        var monthStart = new DateTime(2024, 1, 1);
        var events = new List<Event>
        {
            TestFixtures.CreateEvent(1, "Event 1", "Location 1", new DateTime(2024, 1, 15), 50, true)
        };

        var mockEventsDbSet = CreateMockDbSet(events);
        _mockContext.Setup(c => c.Events).Returns(mockEventsDbSet.Object);

        // Act
        var result = await _controller.Calendar(2024, 1);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<EventCalendarViewModel>(viewResult.Model);
        model.MonthStart.Should().Be(monthStart);
        model.Days.Should().HaveCount(42);
        model.Days.Any(d => d.Events.Any(e => e.Title == "Event 1")).Should().BeTrue();
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(13, 1)]
    [InlineData(1, 0)]
    [InlineData(1, 13)]
    public async Task Calendar_WithInvalidMonthOrYear_ReturnsBadRequest(int month, int year)
    {
        // Act
        var result = await _controller.Calendar(year, month);

        // Assert
        Assert.IsType<BadRequestObjectResult>(result);
    }

    #endregion

    #region Details Tests

    [Fact]
    public async Task Details_WithNullId_ReturnsNotFound()
    {
        // Act
        var result = await _controller.Details(null);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Details_WithNonExistentId_ReturnsNotFound()
    {
        // Arrange
        var mockEventsDbSet = CreateMockDbSet(new List<Event>());
        _mockContext.Setup(c => c.Events).Returns(mockEventsDbSet.Object);

        // Act
        var result = await _controller.Details(999);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Details_WithValidId_ReturnsViewWithEvent()
    {
        // Arrange
        var evt = TestFixtures.CreateEvent(1, "Test Event", "Test Location");
        var mockEventsDbSet = CreateMockDbSet(new List<Event> { evt });
        _mockContext.Setup(c => c.Events).Returns(mockEventsDbSet.Object);

        // Act
        var result = await _controller.Details(1);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<Event>(viewResult.Model);
        model.Id.Should().Be(1);
        model.Title.Should().Be("Test Event");
    }

    #endregion

    #region Create Tests

    [Fact]
    public void Create_ReturnsView()
    {
        // Act
        var result = _controller.Create();

        // Assert
        Assert.IsType<ViewResult>(result);
    }

    [Fact]
    public async Task Create_WithValidModel_RedirectsToIndex()
    {
        // Arrange
        var evt = TestFixtures.CreateEvent(0, "New Event", "New Location");
        _mockContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        // Act
        var result = await _controller.Create(evt);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Index");
        _mockContext.Verify(c => c.Add(It.IsAny<Event>()), Times.Once);
        _mockContext.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Create_WithInvalidModel_ReturnsViewWithModel()
    {
        // Arrange
        var evt = TestFixtures.CreateEvent(0, "New Event", "New Location");
        _controller.ModelState.AddModelError("Title", "Required");

        // Act
        var result = await _controller.Create(evt);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        viewResult.Model.Should().Be(evt);
    }

    #endregion

    #region Edit Tests

    [Fact]
    public async Task Edit_WithNullId_ReturnsNotFound()
    {
        // Act
        var result = await _controller.Edit(null);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Edit_WithNonExistentId_ReturnsNotFound()
    {
        // Arrange
        var mockEventsDbSet = CreateMockDbSet(new List<Event>());
        _mockContext.Setup(c => c.Events).Returns(mockEventsDbSet.Object);
        _mockContext.Setup(c => c.FindAsync<Event>(It.IsAny<object[]>())).ReturnsAsync((Event?)null);

        // Act
        var result = await _controller.Edit(999);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Edit_WithValidId_ReturnsViewWithEvent()
    {
        // Arrange
        var evt = TestFixtures.CreateEvent(1, "Test Event", "Test Location");
        _mockContext.Setup(c => c.FindAsync<Event>(It.IsAny<object[]>())).ReturnsAsync(evt);

        // Act
        var result = await _controller.Edit(1);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<Event>(viewResult.Model);
        model.Id.Should().Be(1);
    }

    [Fact]
    public async Task Edit_Post_WithIdMismatch_ReturnsNotFound()
    {
        // Arrange
        var evt = TestFixtures.CreateEvent(2, "Test Event", "Test Location");

        // Act
        var result = await _controller.Edit(1, evt);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Edit_Post_WithValidModel_RedirectsToIndex()
    {
        // Arrange
        var evt = TestFixtures.CreateEvent(1, "Updated Event", "Updated Location");
        _mockContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        // Act
        var result = await _controller.Edit(1, evt);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Index");
        _mockContext.Verify(c => c.Update(It.IsAny<Event>()), Times.Once);
    }

    [Fact]
    public async Task Edit_Post_WithConcurrencyExceptionAndNonExistentEvent_ReturnsNotFound()
    {
        // Arrange
        var evt = TestFixtures.CreateEvent(1, "Test Event", "Test Location");
        _mockContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DbUpdateConcurrencyException());
        _mockContext.Setup(c => c.Events.AnyAsync(It.IsAny<System.Linq.Expressions.Expression<Func<Event, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        // Act
        var result = await _controller.Edit(1, evt);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    #endregion

    #region Delete Tests

    [Fact]
    public async Task Delete_WithNullId_ReturnsNotFound()
    {
        // Act
        var result = await _controller.Delete(null);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Delete_WithNonExistentId_ReturnsNotFound()
    {
        // Arrange
        var mockEventsDbSet = CreateMockDbSet(new List<Event>());
        _mockContext.Setup(c => c.Events).Returns(mockEventsDbSet.Object);

        // Act
        var result = await _controller.Delete(999);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Delete_WithValidId_ReturnsViewWithEvent()
    {
        // Arrange
        var evt = TestFixtures.CreateEvent(1, "Test Event", "Test Location");
        var mockEventsDbSet = CreateMockDbSet(new List<Event> { evt });
        _mockContext.Setup(c => c.Events).Returns(mockEventsDbSet.Object);

        // Act
        var result = await _controller.Delete(1);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<Event>(viewResult.Model);
        model.Id.Should().Be(1);
    }

    [Fact]
    public async Task DeleteConfirmed_WithValidId_RemovesEventAndRedirects()
    {
        // Arrange
        var evt = TestFixtures.CreateEvent(1, "Test Event", "Test Location");
        _mockContext.Setup(c => c.FindAsync<Event>(It.IsAny<object[]>())).ReturnsAsync(evt);
        _mockContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        // Act
        var result = await _controller.DeleteConfirmed(1);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Index");
        _mockContext.Verify(c => c.Events.Remove(It.IsAny<Event>()), Times.Once);
        _mockContext.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    #region Attendees Tests

    [Fact]
    public async Task Attendees_WithNullId_ReturnsNotFound()
    {
        // Act
        var result = await _controller.Attendees(null);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Attendees_WithNonExistentEventId_ReturnsNotFound()
    {
        // Arrange
        var mockEventsDbSet = CreateMockDbSet(new List<Event>());
        _mockContext.Setup(c => c.Events).Returns(mockEventsDbSet.Object);

        // Act
        var result = await _controller.Attendees(999);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Attendees_WithValidId_ReturnsViewWithEventAndSortedAttendees()
    {
        // Arrange
        var evt = TestFixtures.CreateEventWithAttendees(1, 2, 1, 1); // 2 regular, 1 waitlisted, 1 cancelled
        var mockEventsDbSet = CreateMockDbSet(new List<Event> { evt });
        _mockContext.Setup(c => c.Events).Returns(mockEventsDbSet.Object);

        // Act
        var result = await _controller.Attendees(1);

        // Assert
        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<Event>(viewResult.Model);
        model.Attendees.Should().HaveCount(4);
        // Verify sorting: cancelled first, then waitlisted, then by registration date
        var attendeeList = model.Attendees.ToList();
        attendeeList[0].IsCancelled.Should().BeTrue();
        attendeeList[1].IsWaitlisted.Should().BeTrue();
    }

    #endregion

    #region CheckIn Tests

    [Fact]
    public async Task CheckIn_WithInvalidAttendeeId_ReturnsNotFound()
    {
        // Arrange
        var mockAttendeesDbSet = CreateMockDbSet(new List<Attendee>());
        _mockContext.Setup(c => c.Attendees).Returns(mockAttendeesDbSet.Object);

        // Act
        var result = await _controller.CheckIn(999, 1);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task CheckIn_WithCancelledAttendee_ReturnsNotFound()
    {
        // Arrange
        var attendee = TestFixtures.CreateAttendee(1, 1, "Test", "STU001", "a@b.com", isCancelled: true);
        var mockAttendeesDbSet = CreateMockDbSet(new List<Attendee> { attendee });
        _mockContext.Setup(c => c.Attendees).Returns(mockAttendeesDbSet.Object);

        // Act
        var result = await _controller.CheckIn(1, 1);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task CheckIn_WithWaitlistedAttendee_ReturnsNotFound()
    {
        // Arrange
        var attendee = TestFixtures.CreateAttendee(1, 1, "Test", "STU001", "a@b.com", isWaitlisted: true);
        var mockAttendeesDbSet = CreateMockDbSet(new List<Attendee> { attendee });
        _mockContext.Setup(c => c.Attendees).Returns(mockAttendeesDbSet.Object);

        // Act
        var result = await _controller.CheckIn(1, 1);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task CheckIn_WithValidAttendee_SetsCheckedInAndRedirects()
    {
        // Arrange
        var attendee = TestFixtures.CreateAttendee(1, 1, "Test", "STU001", "a@b.com");
        var mockAttendeesDbSet = CreateMockDbSet(new List<Attendee> { attendee });
        _mockContext.Setup(c => c.Attendees).Returns(mockAttendeesDbSet.Object);
        _mockContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        // Act
        var result = await _controller.CheckIn(1, 1);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Attendees");
        attendee.IsCheckedIn.Should().BeTrue();
        attendee.CheckInTime.Should().NotBeNull();
        _mockContext.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CheckIn_WithAlreadyCheckedInAttendee_DoesNotUpdateTime()
    {
        // Arrange
        var originalCheckInTime = DateTime.Now.AddHours(-1);
        var attendee = TestFixtures.CreateAttendee(1, 1, "Test", "STU001", "a@b.com", isCheckedIn: true, checkInTime: originalCheckInTime);
        var mockAttendeesDbSet = CreateMockDbSet(new List<Attendee> { attendee });
        _mockContext.Setup(c => c.Attendees).Returns(mockAttendeesDbSet.Object);
        _mockContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        // Act
        var result = await _controller.CheckIn(1, 1);

        // Assert
        attendee.CheckInTime.Should().Be(originalCheckInTime);
        _mockContext.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    #endregion

    #region CheckInQr Tests

    [Fact]
    public async Task CheckInQr_WithInvalidToken_ReturnsRedirectWithError()
    {
        // Arrange
        var mockAttendeesDbSet = CreateMockDbSet(new List<Attendee>());
        _mockContext.Setup(c => c.Attendees).Returns(mockAttendeesDbSet.Object);

        // Act
        var result = await _controller.CheckInQr(1, "invalid-token");

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Attendees");
        _controller.TempData["Error"].Should().NotBeNull();
    }

    [Fact]
    public async Task CheckInQr_WithCancelledAttendee_ReturnsRedirectWithError()
    {
        // Arrange
        var attendee = TestFixtures.CreateAttendee(1, 1, "Test", "STU001", "a@b.com", isCancelled: true);
        var mockAttendeesDbSet = CreateMockDbSet(new List<Attendee> { attendee });
        _mockContext.Setup(c => c.Attendees).Returns(mockAttendeesDbSet.Object);

        // Act
        var result = await _controller.CheckInQr(1, attendee.CheckInToken);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        _controller.TempData["Error"].Should().NotBeNull();
    }

    [Fact]
    public async Task CheckInQr_WithWaitlistedAttendee_ReturnsRedirectWithError()
    {
        // Arrange
        var attendee = TestFixtures.CreateAttendee(1, 1, "Test", "STU001", "a@b.com", isWaitlisted: true);
        var mockAttendeesDbSet = CreateMockDbSet(new List<Attendee> { attendee });
        _mockContext.Setup(c => c.Attendees).Returns(mockAttendeesDbSet.Object);

        // Act
        var result = await _controller.CheckInQr(1, attendee.CheckInToken);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        _controller.TempData["Error"].Should().NotBeNull();
    }

    [Fact]
    public async Task CheckInQr_WithValidAttendee_SetsCheckedInAndRedirectsWithSuccess()
    {
        // Arrange
        var attendee = TestFixtures.CreateAttendee(1, 1, "Test", "STU001", "a@b.com");
        var mockAttendeesDbSet = CreateMockDbSet(new List<Attendee> { attendee });
        _mockContext.Setup(c => c.Attendees).Returns(mockAttendeesDbSet.Object);
        _mockContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        // Act
        var result = await _controller.CheckInQr(1, attendee.CheckInToken);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Attendees");
        attendee.IsCheckedIn.Should().BeTrue();
        attendee.CheckInTime.Should().NotBeNull();
        _controller.TempData["Success"].Should().NotBeNull();
    }

    #endregion

    #region QrCode Tests

    [Fact]
    public async Task QrCode_WithNullToken_ReturnsNotFound()
    {
        // Act
        var result = await _controller.QrCode(null!);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task QrCode_WithInvalidToken_ReturnsNotFound()
    {
        // Arrange
        var mockAttendeesDbSet = CreateMockDbSet(new List<Attendee>());
        _mockContext.Setup(c => c.Attendees).Returns(mockAttendeesDbSet.Object);

        // Act
        var result = await _controller.QrCode("invalid-token");

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task QrCode_WithCancelledAttendee_ReturnsNotFound()
    {
        // Arrange
        var attendee = TestFixtures.CreateAttendee(1, 1, "Test", "STU001", "a@b.com", isCancelled: true);
        var mockAttendeesDbSet = CreateMockDbSet(new List<Attendee> { attendee });
        _mockContext.Setup(c => c.Attendees).Returns(mockAttendeesDbSet.Object);

        // Act
        var result = await _controller.QrCode(attendee.CheckInToken);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task QrCode_WithWaitlistedAttendee_ReturnsNotFound()
    {
        // Arrange
        var attendee = TestFixtures.CreateAttendee(1, 1, "Test", "STU001", "a@b.com", isWaitlisted: true);
        var mockAttendeesDbSet = CreateMockDbSet(new List<Attendee> { attendee });
        _mockContext.Setup(c => c.Attendees).Returns(mockAttendeesDbSet.Object);

        // Act
        var result = await _controller.QrCode(attendee.CheckInToken);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task QrCode_WithValidToken_ReturnsSvgContent()
    {
        // Arrange
        var attendee = TestFixtures.CreateAttendee(1, 1, "Test", "STU001", "a@b.com");
        var mockAttendeesDbSet = CreateMockDbSet(new List<Attendee> { attendee });
        _mockContext.Setup(c => c.Attendees).Returns(mockAttendeesDbSet.Object);

        // Act
        var result = await _controller.QrCode(attendee.CheckInToken);

        // Assert
        var contentResult = Assert.IsType<ContentResult>(result);
        contentResult.ContentType.Should().Be("image/svg+xml");
        contentResult.Content.Should().Contain("<svg");
    }

    #endregion

    #region ExportAttendees Tests

    [Fact]
    public async Task ExportAttendees_WithNonExistentEventId_ReturnsNotFound()
    {
        // Arrange
        var mockEventsDbSet = CreateMockDbSet(new List<Event>());
        _mockContext.Setup(c => c.Events).Returns(mockEventsDbSet.Object);

        // Act
        var result = await _controller.ExportAttendees(999);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task ExportAttendees_WithValidEvent_ReturnsCsvFile()
    {
        // Arrange
        var evt = TestFixtures.CreateEventWithAttendees(1, 2, 1, 0);
        var mockEventsDbSet = CreateMockDbSet(new List<Event> { evt });
        var mockAttendeesDbSet = CreateMockDbSet(evt.Attendees);

        _mockContext.Setup(c => c.Events).Returns(mockEventsDbSet.Object);
        _mockContext.Setup(c => c.Attendees).Returns(mockAttendeesDbSet.Object);

        // Act
        var result = await _controller.ExportAttendees(1);

        // Assert
        var fileResult = Assert.IsType<FileContentResult>(result);
        fileResult.ContentType.Should().Be("text/csv; charset=utf-8");
        fileResult.FileDownloadName.Should().StartWith("attendees-");
        fileResult.FileDownloadName.Should().EndWith(".csv");
        fileResult.FileContents.Should().NotBeNull();

        var csvContent = System.Text.Encoding.UTF8.GetString(fileResult.FileContents!);
        csvContent.Should().Contain("Ho ten,Ma sinh vien,Email");
        csvContent.Should().Contain("Test Attendee");
    }

    #endregion

    #region CancelRegistration Tests

    [Fact]
    public async Task CancelRegistration_WithNonExistentAttendee_ReturnsNotFound()
    {
        // Arrange
        var mockAttendeesDbSet = CreateMockDbSet(new List<Attendee>());
        _mockContext.Setup(c => c.Attendees).Returns(mockAttendeesDbSet.Object);
        _mockContext.Setup(c => c.Events.FindAsync(It.IsAny<object[]>())).ReturnsAsync((Event?)null);

        // Act
        var result = await _controller.CancelRegistration(999, 1);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task CancelRegistration_WithNonExistentEvent_ReturnsNotFound()
    {
        // Arrange
        var attendee = TestFixtures.CreateAttendee(1, 1, "Test", "STU001", "a@b.com");
        var mockAttendeesDbSet = CreateMockDbSet(new List<Attendee> { attendee });
        _mockContext.Setup(c => c.Attendees).Returns(mockAttendeesDbSet.Object);
        _mockContext.Setup(c => c.Events.FindAsync(It.IsAny<object[]>())).ReturnsAsync((Event?)null);

        // Act
        var result = await _controller.CancelRegistration(1, 1);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task CancelRegistration_WithAlreadyCancelledAttendee_RedirectsWithoutChanges()
    {
        // Arrange
        var attendee = TestFixtures.CreateAttendee(1, 1, "Test", "STU001", "a@b.com", isCancelled: true);
        var evt = TestFixtures.CreateEvent(1, "Test Event", "Test Location");
        var mockAttendeesDbSet = CreateMockDbSet(new List<Attendee> { attendee });

        _mockContext.Setup(c => c.Attendees).Returns(mockAttendeesDbSet.Object);
        _mockContext.Setup(c => c.Events.FindAsync(It.IsAny<object[]>())).ReturnsAsync(evt);

        // Act
        var result = await _controller.CancelRegistration(1, 1);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        redirectResult.ActionName.Should().Be("Attendees");
    }

    [Fact]
    public async Task CancelRegistration_WithWaitlistPromotion_PromotesNextWaitlisted()
    {
        // Arrange
        var cancelledAttendee = TestFixtures.CreateAttendee(1, 1, "Cancelled", "STU001", "a@b.com");
        var waitlistedAttendee = TestFixtures.CreateAttendee(2, 1, "Waitlisted", "STU002", "c@d.com", isWaitlisted: true);
        var evt = TestFixtures.CreateEvent(1, "Test Event", "Test Location", maxCapacity: 1);

        var mockAttendeesDbSet = CreateMockDbSet(new List<Attendee> { cancelledAttendee, waitlistedAttendee });
        _mockContext.Setup(c => c.Attendees).Returns(mockAttendeesDbSet.Object);
        _mockContext.Setup(c => c.Events.FindAsync(It.IsAny<object[]>())).ReturnsAsync(evt);
        _mockContext.Setup(c => c.Attendees.CountAsync(It.IsAny<System.Linq.Expressions.Expression<Func<Attendee, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(0); // admitted count = 0 < maxCapacity (1)
        _mockContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        _mockContext.Setup(c => c.Database.BeginTransactionAsync(It.IsAny<System.Data.IsolationLevel>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Mock.Of<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction>());

        // Act
        var result = await _controller.CancelRegistration(1, 1);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        cancelledAttendee.IsCancelled.Should().BeTrue();
        waitlistedAttendee.IsWaitlisted.Should().BeFalse();
        _controller.TempData["Success"]?.ToString().Should().Contain("chuyển");
        _mockEmailService.Verify(x => x.SendWaitlistPromotionAsync(waitlistedAttendee, evt, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CancelRegistration_WithoutCapacity_PromotesWaitlisted()
    {
        // Arrange
        var cancelledAttendee = TestFixtures.CreateAttendee(1, 1, "Cancelled", "STU001", "a@b.com");
        var waitlistedAttendee = TestFixtures.CreateAttendee(2, 1, "Waitlisted", "STU002", "c@d.com", isWaitlisted: true);
        var evt = TestFixtures.CreateEvent(1, "Test Event", "Test Location", maxCapacity: 0); // Unlimited

        var mockAttendeesDbSet = CreateMockDbSet(new List<Attendee> { cancelledAttendee, waitlistedAttendee });
        _mockContext.Setup(c => c.Attendees).Returns(mockAttendeesDbSet.Object);
        _mockContext.Setup(c => c.Events.FindAsync(It.IsAny<object[]>())).ReturnsAsync(evt);
        _mockContext.Setup(c => c.Attendees.CountAsync(It.IsAny<System.Linq.Expressions.Expression<Func<Attendee, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(0);
        _mockContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        _mockContext.Setup(c => c.Database.BeginTransactionAsync(It.IsAny<System.Data.IsolationLevel>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Mock.Of<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction>());

        // Act
        var result = await _controller.CancelRegistration(1, 1);

        // Assert
        waitlistedAttendee.IsWaitlisted.Should().BeFalse();
    }

    [Fact]
    public async Task CancelRegistration_NoWaitlisted_JustCancels()
    {
        // Arrange
        var cancelledAttendee = TestFixtures.CreateAttendee(1, 1, "Cancelled", "STU001", "a@b.com");
        var evt = TestFixtures.CreateEvent(1, "Test Event", "Test Location", maxCapacity: 10);

        var mockAttendeesDbSet = CreateMockDbSet(new List<Attendee> { cancelledAttendee });
        _mockContext.Setup(c => c.Attendees).Returns(mockAttendeesDbSet.Object);
        _mockContext.Setup(c => c.Events.FindAsync(It.IsAny<object[]>())).ReturnsAsync(evt);
        _mockContext.Setup(c => c.Attendees.CountAsync(It.IsAny<System.Linq.Expressions.Expression<Func<Attendee, bool>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(0);
        _mockContext.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        _mockContext.Setup(c => c.Database.BeginTransactionAsync(It.IsAny<System.Data.IsolationLevel>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Mock.Of<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction>());

        // Act
        var result = await _controller.CancelRegistration(1, 1);

        // Assert
        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        cancelledAttendee.IsCancelled.Should().BeTrue();
        _controller.TempData["Success"]?.ToString().Should().Contain("hủy");
    }

    #endregion
}