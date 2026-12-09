using AutoFixture;
using ClubEventWeb.Models;
using ClubEventWeb.Services;

namespace ClubEventWeb.Tests.Helpers;

/// <summary>
/// Test data builders for common entities and view models
/// </summary>
public static class TestFixtures
{
    /// <summary>
    /// Creates a valid Event for testing
    /// </summary>
    public static Event CreateEvent(
        int id = 1,
        string title = "Test Event",
        string location = "Test Location",
        DateTime? eventDate = null,
        int maxCapacity = 50,
        bool isActive = true)
    {
        return new Event
        {
            Id = id,
            Title = title,
            Description = "Test description",
            Location = location,
            EventDate = eventDate ?? DateTime.Now.AddDays(7),
            MaxCapacity = maxCapacity,
            IsActive = isActive,
            Attendees = new List<Attendee>()
        };
    }

    /// <summary>
    /// Creates an Event with attendees for testing
    /// </summary>
    public static Event CreateEventWithAttendees(
        int id = 1,
        int attendeeCount = 3,
        int waitlistedCount = 0,
        int cancelledCount = 0)
    {
        var evt = CreateEvent(id);
        var attendees = new List<Attendee>();

        for (int i = 0; i < attendeeCount; i++)
        {
            attendees.Add(CreateAttendee(i + 1, evt.Id, isWaitlisted: false, isCancelled: false));
        }

        for (int i = 0; i < waitlistedCount; i++)
        {
            attendees.Add(CreateAttendee(attendeeCount + i + 1, evt.Id, isWaitlisted: true, isCancelled: false));
        }

        for (int i = 0; i < cancelledCount; i++)
        {
            attendees.Add(CreateAttendee(attendeeCount + waitlistedCount + i + 1, evt.Id, isWaitlisted: false, isCancelled: true));
        }

        evt.Attendees = attendees;
        return evt;
    }

    /// <summary>
    /// Creates a valid Attendee for testing
    /// </summary>
    public static Attendee CreateAttendee(
        int id = 1,
        int eventId = 1,
        string fullName = "Test Attendee",
        string studentId = "TEST123456",
        string email = "attendee@example.com",
        bool isWaitlisted = false,
        bool isCancelled = false,
        bool isCheckedIn = false,
        DateTime? checkInTime = null)
    {
        return new Attendee
        {
            Id = id,
            EventId = eventId,
            FullName = fullName,
            StudentId = studentId,
            Email = email,
            RegistrationDate = DateTime.Now.AddMinutes(-id),
            IsWaitlisted = isWaitlisted,
            IsCancelled = isCancelled,
            IsCheckedIn = isCheckedIn,
            CheckInTime = checkInTime,
            CheckInToken = GenerateTestToken(id)
        };
    }

    /// <summary>
    /// Creates a ClubPost for testing
    /// </summary>
    public static ClubPost CreateClubPost(
        int id = 1,
        string title = "Test Post",
        string content = "Test content",
        string authorUserId = "test-user",
        string authorDisplayName = "Test User")
    {
        return new ClubPost
        {
            Id = id,
            Title = title,
            Content = content,
            AuthorUserId = authorUserId,
            AuthorDisplayName = authorDisplayName,
            CreatedAt = DateTime.UtcNow.AddMinutes(-id),
            Comments = new List<ClubPostComment>()
        };
    }

    /// <summary>
    /// Creates a ClubPost with comments for testing
    /// </summary>
    public static ClubPost CreateClubPostWithComments(
        int id = 1,
        int commentCount = 2)
    {
        var post = CreateClubPost(id);
        var comments = new List<ClubPostComment>();

        for (int i = 0; i < commentCount; i++)
        {
            comments.Add(CreateClubPostComment(i + 1, id));
        }

        post.Comments = comments;
        return post;
    }

    /// <summary>
    /// Creates a ClubPostComment for testing
    /// </summary>
    public static ClubPostComment CreateClubPostComment(
        int id = 1,
        int postId = 1,
        string content = "Test comment",
        string authorUserId = "test-user",
        string authorDisplayName = "Test User")
    {
        return new ClubPostComment
        {
            Id = id,
            PostId = postId,
            Content = content,
            AuthorUserId = authorUserId,
            AuthorDisplayName = authorDisplayName,
            CreatedAt = DateTime.UtcNow.AddMinutes(-id)
        };
    }

    /// <summary>
    /// Creates a LoginViewModel for testing
    /// </summary>
    public static LoginViewModel CreateLoginViewModel(
        string email = "test@example.com",
        string password = "TestPassword123!",
        bool rememberMe = false,
        string? returnUrl = null)
    {
        return new LoginViewModel
        {
            Email = email,
            Password = password,
            RememberMe = rememberMe,
            ReturnUrl = returnUrl
        };
    }

    /// <summary>
    /// Creates a CreateStudentViewModel for testing
    /// </summary>
    public static CreateStudentViewModel CreateStudentViewModel(string email = "student@example.com")
    {
        return new CreateStudentViewModel { Email = email };
    }

    /// <summary>
    /// Creates a CreateStaffViewModel for testing
    /// </summary>
    public static CreateStaffViewModel CreateStaffViewModel(
        string email = "staff@example.com",
        string password = "StaffPassword123!")
    {
        return new CreateStaffViewModel
        {
            Email = email,
            Password = password,
            ConfirmPassword = password
        };
    }

    /// <summary>
    /// Creates a mock IEventEmailService for testing
    /// </summary>
    public static Mock<IEventEmailService> CreateMockEmailService(bool sendSuccess = true)
    {
        var mock = new Mock<IEventEmailService>();
        mock.Setup(x => x.SendRegistrationConfirmationAsync(It.IsAny<Attendee>(), It.IsAny<Event>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(sendSuccess);
        mock.Setup(x => x.SendWaitlistPromotionAsync(It.IsAny<Attendee>(), It.IsAny<Event>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(sendSuccess);
        return mock;
    }

    /// <summary>
    /// Creates an in-memory EmailSmtpOptions for testing
    /// </summary>
    public static EmailSmtpOptions CreateTestEmailOptions()
    {
        return new EmailSmtpOptions
        {
            Host = "smtp.test.com",
            Port = 587,
            Username = "test@test.com",
            AppPassword = "testpassword",
            FromAddress = "test@test.com",
            FromName = "Test ClubEvent",
            UseStartTls = true
        };
    }

    private static string GenerateTestToken(int seed)
    {
        var bytes = new byte[16];
        for (int i = 0; i < 16; i++)
        {
            bytes[i] = (byte)((seed * 31 + i * 7) % 256);
        }
        return Convert.ToHexString(bytes);
    }
}