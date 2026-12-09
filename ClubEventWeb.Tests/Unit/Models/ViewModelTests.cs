using System;
using System.Collections.Generic;
using ClubEventWeb.Models;
using FluentAssertions;
using Xunit;

namespace ClubEventWeb.Tests.Unit.Models;

public class ViewModelTests
{
    #region LoginViewModel Tests

    [Fact]
    public void LoginViewModel_DefaultConstructor_InitializesProperties()
    {
        // Act
        var model = new LoginViewModel();

        // Assert
        model.Email.Should().BeNull();
        model.Password.Should().BeNull();
        model.RememberMe.Should().BeFalse();
        model.ReturnUrl.Should().BeNull();
    }

    [Fact]
    public void LoginViewModel_CanSetAllProperties()
    {
        // Act
        var model = new LoginViewModel
        {
            Email = "test@example.com",
            Password = "Password123!",
            RememberMe = true,
            ReturnUrl = "/Events/Index"
        };

        // Assert
        model.Email.Should().Be("test@example.com");
        model.Password.Should().Be("Password123!");
        model.RememberMe.Should().BeTrue();
        model.ReturnUrl.Should().Be("/Events/Index");
    }

    #endregion

    #region CreateStudentViewModel Tests

    [Fact]
    public void CreateStudentViewModel_DefaultConstructor_InitializesProperties()
    {
        // Act
        var model = new CreateStudentViewModel();

        // Assert
        model.Email.Should().BeNull();
    }

    [Fact]
    public void CreateStudentViewModel_CanSetEmail()
    {
        // Act
        var model = new CreateStudentViewModel { Email = "student@example.com" };

        // Assert
        model.Email.Should().Be("student@example.com");
    }

    #endregion

    #region CreateStaffViewModel Tests

    [Fact]
    public void CreateStaffViewModel_DefaultConstructor_InitializesProperties()
    {
        // Act
        var model = new CreateStaffViewModel();

        // Assert
        model.Email.Should().BeNull();
        model.Password.Should().BeNull();
        model.ConfirmPassword.Should().BeNull();
    }

    [Fact]
    public void CreateStaffViewModel_CanSetAllProperties()
    {
        // Act
        var model = new CreateStaffViewModel
        {
            Email = "staff@example.com",
            Password = "StaffPass123!",
            ConfirmPassword = "StaffPass123!"
        };

        // Assert
        model.Email.Should().Be("staff@example.com");
        model.Password.Should().Be("StaffPass123!");
        model.ConfirmPassword.Should().Be("StaffPass123!");
    }

    #endregion

    #region InitialAdminViewModel Tests

    [Fact]
    public void InitialAdminViewModel_DefaultConstructor_InitializesProperties()
    {
        // Act
        var model = new InitialAdminViewModel();

        // Assert
        model.Email.Should().BeNull();
        model.Password.Should().BeNull();
        model.ConfirmPassword.Should().BeNull();
        model.SetupKey.Should().BeNull();
    }

    #endregion

    #region ChangeInitialPasswordViewModel Tests

    [Fact]
    public void ChangeInitialPasswordViewModel_DefaultConstructor_InitializesProperties()
    {
        // Act
        var model = new ChangeInitialPasswordViewModel();

        // Assert
        model.CurrentPassword.Should().BeNull();
        model.NewPassword.Should().BeNull();
        model.ConfirmPassword.Should().BeNull();
    }

    #endregion

    #region EditStudentViewModel Tests

    [Fact]
    public void EditStudentViewModel_DefaultConstructor_InitializesProperties()
    {
        // Act
        var model = new EditStudentViewModel();

        // Assert
        model.UserId.Should().BeNull();
        model.Email.Should().BeNull();
    }

    #endregion

    #region EditProfileViewModel Tests

    [Fact]
    public void EditProfileViewModel_DefaultConstructor_InitializesProperties()
    {
        // Act
        var model = new EditProfileViewModel();

        // Assert
        model.UserId.Should().BeNull();
        model.DisplayName.Should().BeNull();
        model.Bio.Should().BeNull();
        model.ExistingAvatarUrl.Should().BeNull();
        model.Avatar.Should().BeNull();
        model.RemoveAvatar.Should().BeFalse();
        model.Role.Should().BeNull();
    }

    [Fact]
    public void EditProfileViewModel_CanSetAllProperties()
    {
        // Act
        var model = new EditProfileViewModel
        {
            UserId = "user-1",
            DisplayName = "Test User",
            Bio = "Test bio",
            ExistingAvatarUrl = "/uploads/avatars/test.png",
            RemoveAvatar = true,
            Role = "Student"
        };

        // Assert
        model.UserId.Should().Be("user-1");
        model.DisplayName.Should().Be("Test User");
        model.Bio.Should().Be("Test bio");
        model.ExistingAvatarUrl.Should().Be("/uploads/avatars/test.png");
        model.RemoveAvatar.Should().BeTrue();
        model.Role.Should().Be("Student");
    }

    #endregion

    #region CreateClubPostViewModel Tests

    [Fact]
    public void CreateClubPostViewModel_DefaultConstructor_InitializesProperties()
    {
        // Act
        var model = new CreateClubPostViewModel();

        // Assert
        model.Title.Should().BeNull();
        model.Content.Should().BeNull();
    }

    #endregion

    #region EditClubPostViewModel Tests

    [Fact]
    public void EditClubPostViewModel_DefaultConstructor_InitializesProperties()
    {
        // Act
        var model = new EditClubPostViewModel();

        // Assert
        model.Id.Should().Be(0);
        model.Title.Should().BeNull();
        model.Content.Should().BeNull();
        model.ReturnPage.Should().Be(1);
    }

    #endregion

    #region CreateClubPostCommentViewModel Tests

    [Fact]
    public void CreateClubPostCommentViewModel_DefaultConstructor_InitializesProperties()
    {
        // Act
        var model = new CreateClubPostCommentViewModel();

        // Assert
        model.Content.Should().BeNull();
    }

    #endregion

    #region EventsDashboardViewModel Tests

    [Fact]
    public void EventsDashboardViewModel_DefaultConstructor_InitializesCollections()
    {
        // Act
        var model = new EventsDashboardViewModel();

        // Assert
        model.Events.Should().NotBeNull();
        model.Events.Should().BeEmpty();
    }

    [Fact]
    public void EventsDashboardViewModel_CanSetAllProperties()
    {
        // Act
        var model = new EventsDashboardViewModel
        {
            Events = new List<Event> { new Event { Id = 1, Title = "Event 1" } },
            Search = "search term",
            From = new DateTime(2024, 1, 1),
            To = new DateTime(2024, 12, 31),
            Status = "active",
            TotalEvents = 10,
            ActiveEvents = 5,
            Registrations = 100,
            CheckedIn = 50
        };

        // Assert
        model.Events.Should().HaveCount(1);
        model.Search.Should().Be("search term");
        model.From.Should().Be(new DateTime(2024, 1, 1));
        model.To.Should().Be(new DateTime(2024, 12, 31));
        model.Status.Should().Be("active");
        model.TotalEvents.Should().Be(10);
        model.ActiveEvents.Should().Be(5);
        model.Registrations.Should().Be(100);
        model.CheckedIn.Should().Be(50);
    }

    #endregion

    #region EventCalendarViewModel Tests

    [Fact]
    public void EventCalendarViewModel_DefaultConstructor_InitializesCollections()
    {
        // Act
        var model = new EventCalendarViewModel();

        // Assert
        model.Days.Should().NotBeNull();
        model.Days.Should().BeEmpty();
    }

    #endregion

    #region EventCalendarDayViewModel Tests

    [Fact]
    public void EventCalendarDayViewModel_DefaultConstructor_InitializesCollections()
    {
        // Act
        var model = new EventCalendarDayViewModel();

        // Assert
        model.Events.Should().NotBeNull();
        model.Events.Should().BeEmpty();
    }

    #endregion

    #region ProfileDirectoryViewModel Tests

    [Fact]
    public void ProfileDirectoryViewModel_DefaultConstructor_InitializesCollections()
    {
        // Act
        var model = new ProfileDirectoryViewModel();

        // Assert
        model.Members.Should().NotBeNull();
        model.Members.Should().BeEmpty();
    }

    #endregion

    #region ProfileCardViewModel Tests

    [Fact]
    public void ProfileCardViewModel_DefaultConstructor_InitializesProperties()
    {
        // Act
        var model = new ProfileCardViewModel();

        // Assert
        model.UserId.Should().BeNull();
        model.DisplayName.Should().BeNull();
        model.Role.Should().BeNull();
        model.Bio.Should().BeNull();
        model.AvatarUrl.Should().BeNull();
        model.CanEdit.Should().BeFalse();
    }

    #endregion

    #region CommunityBoardViewModel Tests

    [Fact]
    public void CommunityBoardViewModel_DefaultConstructor_InitializesCollections()
    {
        // Act
        var model = new CommunityBoardViewModel();

        // Assert
        model.Posts.Should().NotBeNull();
        model.Posts.Should().BeEmpty();
        model.Authors.Should().NotBeNull();
        model.Authors.Should().BeEmpty();
        model.Members.Should().NotBeNull();
        model.Members.Should().BeEmpty();
    }

    #endregion

    #region CommunityAuthorViewModel Tests

    [Fact]
    public void CommunityAuthorViewModel_DefaultConstructor_InitializesProperties()
    {
        // Act
        var model = new CommunityAuthorViewModel();

        // Assert
        model.UserId.Should().BeNull();
        model.DisplayName.Should().BeNull();
        model.AvatarUrl.Should().BeNull();
    }

    #endregion
}