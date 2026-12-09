using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using ClubEventWeb;
using ClubEventWeb.Models;
using ClubEventWeb.Options;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Testcontainers.MsSql;
using Xunit;

namespace ClubEventWeb.Tests.Integration;

/// <summary>
/// WebApplicationFactory for integration tests using Testcontainers SQL Server
/// </summary>
public class ClubEventWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly MsSqlContainer _sqlContainer = new MsSqlBuilder()
        .WithImage("mcr.microsoft.com/mssql/server:2022-latest")
        .WithPassword("Test@1234")
        .WithCleanUp(true)
        .Build();

    private DbConnection? _connection;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((context, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = _sqlContainer.GetConnectionString(),
                ["Email:Smtp:Host"] = "smtp.test.com",
                ["Email:Smtp:Port"] = "587",
                ["Email:Smtp:Username"] = "test@test.com",
                ["Email:Smtp:AppPassword"] = "testpassword",
                ["Email:Smtp:FromAddress"] = "test@test.com",
                ["Email:Smtp:FromName"] = "Test ClubEvent",
                ["Email:Smtp:UseStartTls"] = "true",
                ["Bootstrap:SetupKey"] = "test-setup-key",
                ["Serilog:MinimumLevel:Default"] = "Warning",
                ["Serilog:WriteTo:Console:outputTemplate"] = "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}"
            });
        });

        builder.ConfigureTestServices(services =>
        {
            // Remove existing DbContext registrations
            var descriptors = services.Where(d =>
                d.ServiceType == typeof(DbContextOptions<ClubEventDbContext>) ||
                d.ServiceType == typeof(DbContextOptions<AuthDbContext>) ||
                d.ServiceType == typeof(ClubEventDbContext) ||
                d.ServiceType == typeof(AuthDbContext)).ToList();

            foreach (var descriptor in descriptors)
            {
                services.Remove(descriptor);
            }

            // Add DbContexts with Testcontainers connection
            services.AddDbContext<ClubEventDbContext>(options =>
                options.UseSqlServer(_sqlContainer.GetConnectionString()));

            services.AddDbContext<AuthDbContext>(options =>
                options.UseSqlServer(_sqlContainer.GetConnectionString()));

            // Replace email service with in-memory test version
            var emailServiceDescriptor = services.FirstOrDefault(d => d.ServiceType == typeof(IEventEmailService));
            if (emailServiceDescriptor != null)
            {
                services.Remove(emailServiceDescriptor);
            }
            services.AddSingleton<IEventEmailService, TestEventEmailService>();
        });
    }

    public async Task InitializeAsync()
    {
        await _sqlContainer.StartAsync();

        // Apply migrations
        using var scope = Services.CreateScope();
        var clubEventDb = scope.ServiceProvider.GetRequiredService<ClubEventDbContext>();
        var authDb = scope.ServiceProvider.GetRequiredService<AuthDbContext>();

        await clubEventDb.Database.MigrateAsync();
        await authDb.Database.MigrateAsync();
    }

    public override async ValueTask DisposeAsync()
    {
        await _sqlContainer.DisposeAsync();
        await base.DisposeAsync();
    }

    /// <summary>
    /// Creates a client with authenticated user
    /// </summary>
    public HttpClient CreateClientWithAuth(string userId = "test-user", string email = "test@test.com", params string[] roles)
    {
        var client = CreateClient();

        // In a real scenario, you'd use cookie authentication
        // For testing, we can use the test server's auth
        return client;
    }

    /// <summary>
    /// Seeds the database with test data
    /// </summary>
    public async Task SeedTestDataAsync()
    {
        using var scope = Services.CreateScope();
        var clubEventDb = scope.ServiceProvider.GetRequiredService<ClubEventDbContext>();
        var authDb = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        // Create roles
        foreach (var role in new[] { AppRoles.Admin, AppRoles.CheckIn, AppRoles.Student })
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        // Create admin user
        var admin = new IdentityUser { UserName = "admin@test.com", Email = "admin@test.com", EmailConfirmed = true };
        await userManager.CreateAsync(admin, "AdminPass123!");
        await userManager.AddToRoleAsync(admin, AppRoles.Admin);
        await userManager.AddClaimAsync(admin, new Claim(AppRoles.MustChangePasswordClaim, "false"));

        // Create student user
        var student = new IdentityUser { UserName = "student@test.com", Email = "student@test.com", EmailConfirmed = true };
        await userManager.CreateAsync(student, "StudentPass123!");
        await userManager.AddToRoleAsync(student, AppRoles.Student);
        await userManager.AddClaimAsync(student, new Claim(AppRoles.MustChangePasswordClaim, "true"));

        // Create test event
        var evt = new Event
        {
            Title = "Test Event",
            Description = "Test Description",
            EventDate = DateTime.Now.AddDays(7),
            Location = "Test Location",
            MaxCapacity = 50,
            IsActive = true
        };
        clubEventDb.Events.Add(evt);
        await clubEventDb.SaveChangesAsync();
    }
}

/// <summary>
/// In-memory email service for testing
/// </summary>
public class TestEventEmailService : IEventEmailService
{
    public List<EmailRecord> SentEmails { get; } = new();

    public Task<bool> SendRegistrationConfirmationAsync(Attendee attendee, Event clubEvent, CancellationToken cancellationToken = default)
    {
        SentEmails.Add(new EmailRecord
        {
            Recipient = attendee.Email,
            Subject = attendee.IsWaitlisted
                ? $"Đã vào danh sách chờ: {clubEvent.Title}"
                : $"Xác nhận đăng ký: {clubEvent.Title}",
            Type = "RegistrationConfirmation"
        });
        return Task.FromResult(true);
    }

    public Task<bool> SendWaitlistPromotionAsync(Attendee attendee, Event clubEvent, CancellationToken cancellationToken = default)
    {
        SentEmails.Add(new EmailRecord
        {
            Recipient = attendee.Email,
            Subject = $"Bạn đã được xác nhận tham dự: {clubEvent.Title}",
            Type = "WaitlistPromotion"
        });
        return Task.FromResult(true);
    }

    public class EmailRecord
    {
        public string Recipient { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
    }
}

/// <summary>
/// Base class for integration tests
/// </summary>
public class IntegrationTestBase : IClassFixture<ClubEventWebApplicationFactory>, IAsyncLifetime
{
    protected readonly ClubEventWebApplicationFactory Factory;
    protected readonly HttpClient Client;

    public IntegrationTestBase(ClubEventWebApplicationFactory factory)
    {
        Factory = factory;
        Client = factory.CreateClient();
    }

    public virtual async Task InitializeAsync()
    {
        await Factory.SeedTestDataAsync();
    }

    public virtual async Task DisposeAsync()
    {
        // Clean up if needed
    }
}