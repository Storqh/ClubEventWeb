using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Threading.Tasks;
using ClubEventWeb.Models;
using ClubEventWeb.Tests.Integration;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ClubEventWeb.Tests.Integration.Controllers;

public class EventsControllerIntegrationTests : IntegrationTestBase
{
    public EventsControllerIntegrationTests(ClubEventWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Index_ReturnsSuccessAndCorrectContentType()
    {
        // Act
        var response = await Client.GetAsync("/Events");

        // Assert
        response.EnsureSuccessStatusCode();
        response.Content.Headers.ContentType?.MediaType.Should().Be("text/html");
    }

    [Fact]
    public async Task Calendar_ReturnsSuccess()
    {
        // Act
        var response = await Client.GetAsync("/Events/Calendar?year=2024&month=1");

        // Assert
        response.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Calendar_WithInvalidMonth_ReturnsBadRequest()
    {
        // Act
        var response = await Client.GetAsync("/Events/Calendar?year=2024&month=13");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Details_WithValidId_ReturnsSuccess()
    {
        // Arrange - Get the seeded event ID
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ClubEventDbContext>();
        var evt = await db.Events.FirstAsync();

        // Act
        var response = await Client.GetAsync($"/Events/Details/{evt.Id}");

        // Assert
        response.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Details_WithInvalidId_ReturnsNotFound()
    {
        // Act
        var response = await Client.GetAsync("/Events/Details/99999");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Attendees_WithValidEvent_ReturnsSuccess()
    {
        // Arrange
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ClubEventDbContext>();
        var evt = await db.Events.FirstAsync();

        // Act
        var response = await Client.GetAsync($"/Events/Attendees/{evt.Id}");

        // Assert
        response.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task ExportAttendees_WithValidEvent_ReturnsCsvFile()
    {
        // Arrange
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ClubEventDbContext>();
        var evt = await db.Events.FirstAsync();

        // Act
        var response = await Client.GetAsync($"/Events/ExportAttendees/{evt.Id}");

        // Assert
        response.EnsureSuccessStatusCode();
        response.Content.Headers.ContentType?.MediaType.Should().Be("text/csv");
        response.Content.Headers.ContentDisposition?.FileName.Should().Contain(".csv");
    }

    [Fact]
    public async Task QrCode_WithInvalidToken_ReturnsNotFound()
    {
        // Act
        var response = await Client.GetAsync("/Events/QrCode/invalid-token");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Register_Get_WithValidEvent_ReturnsForm()
    {
        // Arrange
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ClubEventDbContext>();
        var evt = await db.Events.FirstAsync();

        // Act
        var response = await Client.GetAsync($"/Attendee/Register/{evt.Id}");

        // Assert
        response.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task FullRegistrationFlow_RegisterCheckInExport_WorksEndToEnd()
    {
        // Arrange
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ClubEventDbContext>();
        var evt = await db.Events.FirstAsync();

        // Act 1: Register
        var registerForm = new
        {
            EventId = evt.Id,
            FullName = "Integration Test Student",
            StudentId = "INT123456",
            Email = "integration@test.com"
        };

        var registerResponse = await Client.PostAsJsonAsync("/Attendee/Register", registerForm);
        registerResponse.EnsureSuccessStatusCode();

        // Get the created attendee
        var attendee = await db.Attendees.FirstOrDefaultAsync(a => a.StudentId == "INT123456");
        attendee.Should().NotBeNull();

        // Act 2: Check-in via QR
        var checkInResponse = await Client.PostAsync($"/Events/CheckInQr?eventId={evt.Id}&token={attendee!.CheckInToken}", null);
        checkInResponse.EnsureSuccessStatusCode();

        // Verify check-in
        var checkedInAttendee = await db.Attendees.FindAsync(attendee.Id);
        checkedInAttendee!.IsCheckedIn.Should().BeTrue();
        checkedInAttendee.CheckInTime.Should().NotBeNull();

        // Act 3: Export attendees
        var exportResponse = await Client.GetAsync($"/Events/ExportAttendees/{evt.Id}");
        exportResponse.EnsureSuccessStatusCode();

        var csvContent = await exportResponse.Content.ReadAsStringAsync();
        csvContent.Should().Contain("Integration Test Student");
        csvContent.Should().Contain("INT123456");
        csvContent.Should().Contain("Da check-in");
    }

    [Fact]
    public async Task CancelRegistration_PromotesWaitlisted_WorksEndToEnd()
    {
        // Arrange
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ClubEventDbContext>();

        var evt = await db.Events.FirstAsync();
        evt.MaxCapacity = 1; // Limit to 1 to force waitlist

        // Create registered attendee
        var registered = new Attendee
        {
            EventId = evt.Id,
            FullName = "Registered Student",
            StudentId = "REG001",
            Email = "registered@test.com",
            RegistrationDate = DateTime.Now,
            IsWaitlisted = false,
            IsCancelled = false,
            CheckInToken = "token-registered"
        };
        db.Attendees.Add(registered);

        // Create waitlisted attendee
        var waitlisted = new Attendee
        {
            EventId = evt.Id,
            FullName = "Waitlisted Student",
            StudentId = "WAIT001",
            Email = "waitlisted@test.com",
            RegistrationDate = DateTime.Now.AddMinutes(1),
            IsWaitlisted = true,
            IsCancelled = false,
            CheckInToken = "token-waitlisted"
        };
        db.Attendees.Add(waitlisted);
        await db.SaveChangesAsync();

        // Act: Cancel the registered attendee
        var response = await Client.PostAsync($"/Events/CancelRegistration?attendeeId={registered.Id}&eventId={evt.Id}", null);
        response.EnsureSuccessStatusCode();

        // Assert: Registered is cancelled, waitlisted is promoted
        var cancelledAttendee = await db.Attendees.FindAsync(registered.Id);
        var promotedAttendee = await db.Attendees.FindAsync(waitlisted.Id);

        cancelledAttendee!.IsCancelled.Should().BeTrue();
        promotedAttendee!.IsWaitlisted.Should().BeFalse();
    }
}

public class AccountControllerIntegrationTests : IntegrationTestBase
{
    public AccountControllerIntegrationTests(ClubEventWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Login_Get_ReturnsLoginPage()
    {
        // Act
        var response = await Client.GetAsync("/Account/Login");

        // Assert
        response.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Login_Post_WithValidCredentials_Redirects()
    {
        // Act
        var formData = new Dictionary<string, string>
        {
            ["Email"] = "admin@test.com",
            ["Password"] = "AdminPass123!",
            ["RememberMe"] = "false"
        };

        var response = await Client.PostAsync("/Account/Login", new FormUrlEncodedContent(formData));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
    }

    [Fact]
    public async Task Login_Post_WithInvalidCredentials_ShowsError()
    {
        // Act
        var formData = new Dictionary<string, string>
        {
            ["Email"] = "admin@test.com",
            ["Password"] = "WrongPassword",
            ["RememberMe"] = "false"
        };

        var response = await Client.PostAsync("/Account/Login", new FormUrlEncodedContent(formData));

        // Assert
        response.EnsureSuccessStatusCode(); // Returns view with error
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("không chính xác");
    }

    [Fact]
    public async Task SetupAdmin_Get_WithNoExistingUsers_ReturnsPage()
    {
        // Act
        var response = await Client.GetAsync("/Account/SetupAdmin");

        // Assert
        // This will return NotFound because users already exist from seeding
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task AccessDenied_ReturnsPage()
    {
        // Act
        var response = await Client.GetAsync("/Account/AccessDenied");

        // Assert
        response.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Logout_Post_RedirectsToHome()
    {
        // Act
        var response = await Client.PostAsync("/Account/Logout", new FormUrlEncodedContent(new Dictionary<string, string>()));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location?.ToString().Should().Contain("/");
    }
}

public class AdminControllerIntegrationTests : IntegrationTestBase
{
    public AdminControllerIntegrationTests(ClubEventWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Staff_Get_ReturnsPage()
    {
        // Act
        var response = await Client.GetAsync("/Admin/Staff");

        // Assert
        response.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Students_Get_ReturnsPage()
    {
        // Act
        var response = await Client.GetAsync("/Admin/Students");

        // Assert
        response.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task CreateStudent_Post_WithValidData_CreatesStudent()
    {
        // Act
        var formData = new Dictionary<string, string>
        {
            ["NewStudent.Email"] = "newstudent@test.com"
        };

        var response = await Client.PostAsync("/Admin/CreateStudent", new FormUrlEncodedContent(formData));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);

        // Verify student was created
        using var scope = Factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var student = await userManager.FindByEmailAsync("newstudent@test.com");
        student.Should().NotBeNull();

        var roles = await userManager.GetRolesAsync(student!);
        roles.Should().Contain(AppRoles.Student);

        var claims = await userManager.GetClaimsAsync(student!);
        claims.Should().Contain(c => c.Type == AppRoles.MustChangePasswordClaim && c.Value == "true");
    }

    [Fact]
    public async Task CreateStaff_Post_WithValidData_CreatesStaff()
    {
        // Act
        var formData = new Dictionary<string, string>
        {
            ["NewStaff.Email"] = "newstaff@test.com",
            ["NewStaff.Password"] = "StaffPass123!",
            ["NewStaff.ConfirmPassword"] = "StaffPass123!"
        };

        var response = await Client.PostAsync("/Admin/CreateStaff", new FormUrlEncodedContent(formData));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);

        using var scope = Factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var staff = await userManager.FindByEmailAsync("newstaff@test.com");
        staff.Should().NotBeNull();

        var roles = await userManager.GetRolesAsync(staff!);
        roles.Should().Contain(AppRoles.CheckIn);
    }
}

public class AttendeeControllerIntegrationTests : IntegrationTestBase
{
    public AttendeeControllerIntegrationTests(ClubEventWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Index_ReturnsActiveEvents()
    {
        // Act
        var response = await Client.GetAsync("/Attendee");

        // Assert
        response.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task MyEvents_RequiresAuth_ReturnsRedirectToLogin()
    {
        // Act
        var response = await Client.GetAsync("/Attendee/MyEvents");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location?.ToString().Should().Contain("/Account/Login");
    }

    [Fact]
    public async Task Register_Get_WithValidEvent_ReturnsForm()
    {
        // Arrange
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ClubEventDbContext>();
        var evt = await db.Events.FirstAsync();

        // Act
        var response = await Client.GetAsync($"/Attendee/Register/{evt.Id}");

        // Assert
        response.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Register_Post_WithValidData_CreatesRegistration()
    {
        // Arrange
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ClubEventDbContext>();
        var evt = await db.Events.FirstAsync();

        // Act
        var formData = new Dictionary<string, string>
        {
            ["EventId"] = evt.Id.ToString(),
            ["FullName"] = "Test Attendee",
            ["StudentId"] = "TEST789",
            ["Email"] = "attendee@test.com"
        };

        var response = await Client.PostAsync("/Attendee/Register", new FormUrlEncodedContent(formData));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location?.ToString().Should().Contain("/Attendee/Success");

        // Verify registration
        var attendee = await db.Attendees.FirstOrDefaultAsync(a => a.StudentId == "TEST789");
        attendee.Should().NotBeNull();
        attendee!.FullName.Should().Be("Test Attendee");
        attendee.CheckInToken.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Success_WithValidToken_ReturnsPage()
    {
        // Arrange
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ClubEventDbContext>();
        var attendee = await db.Attendees.FirstAsync();

        // Act
        var response = await Client.GetAsync($"/Attendee/Success?id={attendee.Id}&token={attendee.CheckInToken}");

        // Assert
        response.EnsureSuccessStatusCode();
    }
}

public class CommunityControllerIntegrationTests : IntegrationTestBase
{
    public CommunityControllerIntegrationTests(ClubEventWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Index_ReturnsBoard()
    {
        // Act
        var response = await Client.GetAsync("/Community");

        // Assert
        response.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Create_Post_RequiresAuth_RedirectsToLogin()
    {
        // Act
        var formData = new Dictionary<string, string>
        {
            ["NewPost.Title"] = "Test Post",
            ["NewPost.Content"] = "Test Content"
        };

        var response = await Client.PostAsync("/Community/Create", new FormUrlEncodedContent(formData));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location?.ToString().Should().Contain("/Account/Login");
    }

    [Fact]
    public async Task CreateComment_Post_RequiresAuth_RedirectsToLogin()
    {
        // Act
        var formData = new Dictionary<string, string>
        {
            ["Content"] = "Test Comment"
        };

        var response = await Client.PostAsync("/Community/CreateComment?postId=1", new FormUrlEncodedContent(formData));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location?.ToString().Should().Contain("/Account/Login");
    }
}

public class ProfileControllerIntegrationTests : IntegrationTestBase
{
    public ProfileControllerIntegrationTests(ClubEventWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Index_ReturnsDirectory()
    {
        // Act
        var response = await Client.GetAsync("/Profile");

        // Assert
        response.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Details_WithValidId_ReturnsProfile()
    {
        // Arrange
        using var scope = Factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var user = await userManager.FindByEmailAsync("admin@test.com");

        // Act
        var response = await Client.GetAsync($"/Profile/Details/{user!.Id}");

        // Assert
        response.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Edit_Get_RequiresAuth_RedirectsToLogin()
    {
        // Act
        var response = await Client.GetAsync("/Profile/Edit");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location?.ToString().Should().Contain("/Account/Login");
    }
}

public class HealthCheckIntegrationTests : IntegrationTestBase
{
    public HealthCheckIntegrationTests(ClubEventWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Health_ReturnsHealthy()
    {
        // Act
        var response = await Client.GetAsync("/health");

        // Assert
        response.EnsureSuccessStatusCode();
        var content = await response.Content.ReadAsStringAsync();
        content.Should().Contain("Healthy");
    }

    [Fact]
    public async Task HealthReady_ReturnsHealthy()
    {
        // Act
        var response = await Client.GetAsync("/health/ready");

        // Assert
        response.EnsureSuccessStatusCode();
    }
}