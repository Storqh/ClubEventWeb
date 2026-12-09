using System.Security.Claims;
using System.Security.Principal;
using AutoFixture;
using AutoFixture.Kernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace ClubEventWeb.Tests.Helpers;

/// <summary>
/// Base class for unit tests providing common test infrastructure
/// </summary>
public abstract class TestBase
{
    protected readonly Fixture Fixture;

    protected TestBase()
    {
        Fixture = new Fixture();
        Fixture.Behaviors.OfType<ThrowingRecursionBehavior>().ToList()
            .ForEach(b => Fixture.Behaviors.Remove(b));
        Fixture.Behaviors.Add(new OmitOnRecursionBehavior());

        // Customizations for common types
        Fixture.Customize<ClaimsPrincipal>(c => c.FromFactory(() => CreateTestUser()));
        Fixture.Customize<ControllerContext>(c => c.FromFactory(() => CreateControllerContext()));
        Fixture.Customize<TempDataDictionary>(c => c.FromFactory(() => new TempDataDictionary(new DefaultHttpContext(), Mock.Of<ITempDataProvider>())));
    }

    /// <summary>
    /// Creates a test ClaimsPrincipal with default claims
    /// </summary>
    protected static ClaimsPrincipal CreateTestUser(string userId = "test-user-id", string email = "test@example.com", params string[] roles)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId),
            new(ClaimTypes.Name, email),
            new(ClaimTypes.Email, email)
        };

        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        var identity = new ClaimsIdentity(claims, "TestAuth");
        return new ClaimsPrincipal(identity);
    }

    /// <summary>
    /// Creates a ControllerContext with a test user
    /// </summary>
    protected static ControllerContext CreateControllerContext(ClaimsPrincipal? user = null)
    {
        var httpContext = new DefaultHttpContext
        {
            User = user ?? CreateTestUser()
        };

        return new ControllerContext
        {
            HttpContext = httpContext
        };
    }

    /// <summary>
    /// Creates a mock DbSet for in-memory testing
    /// </summary>
    protected static Mock<DbSet<T>> CreateMockDbSet<T>(IEnumerable<T> data) where T : class
    {
        var queryable = data.AsQueryable();
        var mockSet = new Mock<DbSet<T>>();
        mockSet.As<IQueryable<T>>().Setup(m => m.Provider).Returns(queryable.Provider);
        mockSet.As<IQueryable<T>>().Setup(m => m.Expression).Returns(queryable.Expression);
        mockSet.As<IQueryable<T>>().Setup(m => m.ElementType).Returns(queryable.ElementType);
        mockSet.As<IQueryable<T>>().Setup(m => m.GetEnumerator()).Returns(queryable.GetEnumerator);
        return mockSet;
    }
}

/// <summary>
/// AutoFixture customization for creating test entities
/// </summary>
public class TestCustomization : ICustomization
{
    public void Customize(IFixture fixture)
    {
        fixture.Customize<Event>(c => c
            .With(e => e.Id, 0)
            .With(e => e.Title, "Test Event")
            .With(e => e.Location, "Test Location")
            .With(e => e.EventDate, DateTime.Now.AddDays(7))
            .With(e => e.MaxCapacity, 50)
            .With(e => e.IsActive, true)
            .Without(e => e.Attendees));

        fixture.Customize<Attendee>(c => c
            .With(a => a.Id, 0)
            .With(a => a.FullName, "Test Attendee")
            .With(a => a.StudentId, "TEST123456")
            .With(a => a.Email, "attendee@example.com")
            .With(a => a.RegistrationDate, DateTime.Now)
            .With(a => a.CheckInToken, new string('a', 32))
            .Without(a => a.Event));

        fixture.Customize<ClubPost>(c => c
            .With(p => p.Id, 0)
            .With(p => p.Title, "Test Post")
            .With(p => p.Content, "Test content")
            .With(p => p.AuthorUserId, "test-user")
            .With(p => p.AuthorDisplayName, "Test User")
            .With(p => p.CreatedAt, DateTime.UtcNow)
            .Without(p => p.Comments));

        fixture.Customize<ClubPostComment>(c => c
            .With(c => c.Id, 0)
            .With(c => c.Content, "Test comment")
            .With(c => c.AuthorUserId, "test-user")
            .With(c => c.AuthorDisplayName, "Test User")
            .With(c => c.CreatedAt, DateTime.UtcNow)
            .Without(c => c.Post));
    }
}

/// <summary>
/// Theory data attribute using AutoFixture with test customization
/// </summary>
public class AutoTestDataAttribute : AutoDataAttribute
{
    public AutoTestDataAttribute() : base(() => new Fixture().Customize(new TestCustomization()))
    {
    }
}