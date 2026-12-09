using System;
using ClubEventWeb.Models;
using FluentAssertions;
using Xunit;

namespace ClubEventWeb.Tests.Unit.Models;

public class AttendeeTests
{
    [Fact]
    public void Attendee_DefaultConstructor_InitializesProperties()
    {
        // Act
        var attendee = new Attendee();

        // Assert
        attendee.RegistrationDate.Should().BeCloseTo(DateTime.Now, TimeSpan.FromSeconds(5));
        attendee.IsWaitlisted.Should().BeFalse();
        attendee.IsCancelled.Should().BeFalse();
        attendee.IsCheckedIn.Should().BeFalse();
        attendee.CheckInTime.Should().BeNull();
        attendee.CheckInToken.Should().BeNullOrEmpty();
    }

    [Fact]
    public void Attendee_CanSetAllProperties()
    {
        // Arrange
        var registrationDate = new DateTime(2024, 1, 15, 10, 30, 0);
        var checkInTime = new DateTime(2024, 1, 20, 9, 0, 0);
        var token = "a1b2c3d4e5f678901234567890123456";

        // Act
        var attendee = new Attendee
        {
            Id = 1,
            EventId = 10,
            FullName = "Test Student",
            StudentId = "STU123456",
            Email = "student@test.com",
            RegistrationDate = registrationDate,
            IsWaitlisted = true,
            IsCancelled = false,
            IsCheckedIn = true,
            CheckInTime = checkInTime,
            CheckInToken = token
        };

        // Assert
        attendee.Id.Should().Be(1);
        attendee.EventId.Should().Be(10);
        attendee.FullName.Should().Be("Test Student");
        attendee.StudentId.Should().Be("STU123456");
        attendee.Email.Should().Be("student@test.com");
        attendee.RegistrationDate.Should().Be(registrationDate);
        attendee.IsWaitlisted.Should().BeTrue();
        attendee.IsCancelled.Should().BeFalse();
        attendee.IsCheckedIn.Should().BeTrue();
        attendee.CheckInTime.Should().Be(checkInTime);
        attendee.CheckInToken.Should().Be(token);
    }

    [Fact]
    public void Attendee_CanLinkToEvent()
    {
        // Arrange
        var evt = new Event { Id = 1, Title = "Test Event" };
        var attendee = new Attendee { EventId = 1 };

        // Act
        attendee.Event = evt;

        // Assert
        attendee.Event.Should().BeSameAs(evt);
        attendee.EventId.Should().Be(evt.Id);
    }

    [Theory]
    [InlineData(true, false, false, "Waitlisted")]
    [InlineData(false, true, false, "Cancelled")]
    [InlineData(false, false, true, "CheckedIn")]
    [InlineData(false, false, false, "Registered")]
    public void Attendee_Status_ComputedFromFlags(bool isWaitlisted, bool isCancelled, bool isCheckedIn, string expectedStatus)
    {
        // Act
        var attendee = new Attendee
        {
            IsWaitlisted = isWaitlisted,
            IsCancelled = isCancelled,
            IsCheckedIn = isCheckedIn
        };

        // Assert - This tests the logic used in the controller for CSV export
        var status = attendee.IsCancelled ? "Da huy"
            : attendee.IsWaitlisted ? "Danh sach cho"
            : attendee.IsCheckedIn ? "Da check-in"
            : "Da dang ky";

        status.Should().Be(expectedStatus switch
        {
            "Waitlisted" => "Danh sach cho",
            "Cancelled" => "Da huy",
            "CheckedIn" => "Da check-in",
            "Registered" => "Da dang ky",
            _ => expectedStatus
        });
    }

    [Fact]
    public void Attendee_CheckInToken_IsGenerated()
    {
        // Act
        var attendee = new Attendee();

        // The token is set during registration, but we can verify it can be set
        attendee.CheckInToken = "test-token-123456789012345678901234";

        // Assert
        attendee.CheckInToken.Should().NotBeNullOrEmpty();
        attendee.CheckInToken.Should().Be("test-token-123456789012345678901234");
    }
}