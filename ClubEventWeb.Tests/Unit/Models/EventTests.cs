using System;
using ClubEventWeb.Models;
using FluentAssertions;
using Xunit;

namespace ClubEventWeb.Tests.Unit.Models;

public class EventTests
{
    [Fact]
    public void Event_DefaultConstructor_InitializesCollections()
    {
        // Act
        var evt = new Event();

        // Assert
        evt.Attendees.Should().NotBeNull();
        evt.Attendees.Should().BeEmpty();
    }

    [Fact]
    public void Event_CanSetAllProperties()
    {
        // Arrange
        var eventDate = new DateTime(2024, 12, 25, 14, 30, 0);
        var createdAt = DateTime.UtcNow;

        // Act
        var evt = new Event
        {
            Id = 1,
            Title = "Test Event",
            Description = "Test Description",
            EventDate = eventDate,
            Location = "Test Location",
            MaxCapacity = 100,
            IsActive = true
        };

        // Assert
        evt.Id.Should().Be(1);
        evt.Title.Should().Be("Test Event");
        evt.Description.Should().Be("Test Description");
        evt.EventDate.Should().Be(eventDate);
        evt.Location.Should().Be("Test Location");
        evt.MaxCapacity.Should().Be(100);
        evt.IsActive.Should().BeTrue();
    }

    [Fact]
    public void Event_WithZeroMaxCapacity_IndicatesUnlimitedCapacity()
    {
        // Act
        var evt = new Event { MaxCapacity = 0 };

        // Assert
        evt.MaxCapacity.Should().Be(0);
    }

    [Fact]
    public void Event_CanAddAttendees()
    {
        // Arrange
        var evt = new Event();
        var attendee1 = new Attendee { Id = 1, FullName = "Attendee 1", StudentId = "STU001", Email = "a1@test.com" };
        var attendee2 = new Attendee { Id = 2, FullName = "Attendee 2", StudentId = "STU002", Email = "a2@test.com" };

        // Act
        evt.Attendees.Add(attendee1);
        evt.Attendees.Add(attendee2);

        // Assert
        evt.Attendees.Should().HaveCount(2);
        evt.Attendees.Should().Contain(attendee1);
        evt.Attendees.Should().Contain(attendee2);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Event_IsActive_ReflectsStatus(bool isActive)
    {
        // Act
        var evt = new Event { IsActive = isActive };

        // Assert
        evt.IsActive.Should().Be(isActive);
    }
}