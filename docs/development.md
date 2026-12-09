# Developer Guide

## Project Structure

```
ClubEventWeb/
├── Controllers/           # MVC Controllers (6)
│   ├── AccountController.cs      # Authentication, admin setup
│   ├── AdminController.cs        # Staff/Student management
│   ├── AttendeeController.cs     # Event registration, my events
│   ├── CommunityController.cs    # Posts, comments, board
│   ├── EventsController.cs       # Event CRUD, attendees, check-in, QR, export
│   └── ProfileController.cs      # Profiles, avatars, directory
├── Models/                # Domain models & ViewModels
│   ├── AppRoles.cs              # Role constants (Admin, CheckIn, Student)
│   ├── ProfileClaims.cs         # Claim type constants
│   ├── Event.cs                 # Event entity
│   ├── Attendee.cs              # Attendee entity
│   ├── ClubPost.cs              # Community post entity
│   ├── ClubPostComment.cs       # Comment entity
│   └── ViewModels/              # All ViewModels
├── Services/              # Business logic services
│   ├── IEventEmailService.cs    # Email interface
│   └── SmtpEventEmailService.cs # MailKit implementation
├── Options/               # Configuration classes
│   └── EmailSmtpOptions.cs      # Validated SMTP settings
├── HealthChecks/          # Health check implementations
│   └── EmailConfigurationHealthCheck.cs
├── Migrations/            # EF Core migrations (per DbContext)
│   ├── ClubEvent/               # Event database migrations
│   └── Auth/                    # Identity database migrations
├── Views/                 # Razor Views (Bootstrap 5 + Glassmorphism)
│   ├── Account/
│   ├── Admin/
│   ├── Attendee/
│   ├── Community/
│   ├── Events/
│   ├── Profile/
│   ├── Shared/
│   └── _ViewImports.cshtml
├── wwwroot/               # Static assets
│   ├── css/
│   ├── js/
│   ├── lib/                   # Client-side libraries
│   └── uploads/               # User uploads (avatars)
├── Program.cs             # Application entry point
├── ClubEventWeb.csproj    # Project file
└── appsettings.json       # Configuration

ClubEventWeb.Tests/
├── Unit/
│   ├── Controllers/     # 6 controller test classes
│   ├── Services/        # SmtpEventEmailService tests
│   └── Models/          # Entity and ViewModel tests
├── Integration/
│   ├── Controllers/     # Full pipeline integration tests
│   └── WebApplicationFactory.cs  # Testcontainers setup
├── Helpers/
│   ├── TestBase.cs              # Base test class with AutoFixture/Moq
│   ├── TestFixtures.cs          # Test data builders
│   └── GlobalUsings.cs          # Global usings for tests
└── ClubEventWeb.Tests.csproj
```

## Coding Conventions

### C# Style
- **Nullable reference types enabled** - Use `?` for nullable, avoid `!` null-forgiving
- **Primary constructors** for records and services
- **File-scoped namespaces** (`namespace ClubEventWeb.Controllers;`)
- **Expression-bodied members** for simple properties/methods
- **Pattern matching** over `is`/`as` checks
- **Records** for DTOs and immutable data
- **Global usings** in `GlobalUsings.cs` (test project)

### Naming
| Element | Convention | Example |
|---------|------------|---------|
| Classes/Interfaces | PascalCase | `EventEmailService` |
| Methods/Properties | PascalCase | `SendRegistrationConfirmationAsync` |
| Parameters/Locals | camelCase | `clubEvent`, `attendee` |
| Constants | PascalCase | `MaximumAvatarSize` |
| Private fields | `_camelCase` | `_logger` |
| Interfaces | `I` prefix | `IEventEmailService` |

### Controller Patterns
```csharp
// GET actions return ViewResult
[HttpGet]
public async Task<IActionResult> ActionName(int? id)
{
    if (id == null) return NotFound();
    var entity = await _context.Entities.FindAsync(id);
    return entity == null ? NotFound() : View(entity);
}

// POST actions use ValidateAntiForgeryToken
[HttpPost]
[ValidateAntiForgeryToken]
public async Task<IActionResult> ActionName(Entity model)
{
    if (!ModelState.IsValid) return View(model);
    await _context.SaveChangesAsync();
    return RedirectToAction(nameof(Index));
}
```

### Async/Await
- All I/O operations use `async`/`await`
- `CancellationToken` passed through call chain
- `ConfigureAwait(false)` not needed in ASP.NET Core

### Error Handling
- Validation errors → `ModelState.AddModelError()` → return View
- Not found → `NotFound()` (404)
- Unauthorized → `Forbid()` (403) or redirect to login
- Business logic errors → `TempData["Error"]` + redirect

## Adding New Features

### 1. New Entity

```csharp
// Models/NewEntity.cs
namespace ClubEventWeb.Models;

public sealed class NewEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    
    // Navigation
    public int RelatedId { get; set; }
    public RelatedEntity Related { get; set; } = null!;
}
```

```csharp
// Add to ClubEventDbContext.cs
public DbSet<NewEntity> NewEntities { get; set; } = null!;

// In OnModelCreating
modelBuilder.Entity<NewEntity>(entity =>
{
    entity.HasIndex(e => e.RelatedId);
});
```

```bash
# Create migration
dotnet ef migrations add AddNewEntity --context ClubEventDbContext --output-dir Migrations/ClubEvent
```

### 2. New Service

```csharp
// Services/IMyService.cs
public interface IMyService
{
    Task<Result> DoSomethingAsync(CancellationToken ct = default);
}

// Services/MyService.cs
public sealed class MyService : IMyService
{
    private readonly ILogger<MyService> _logger;
    
    public MyService(ILogger<MyService> logger) => _logger = logger;
    
    public async Task<Result> DoSomethingAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("Doing something");
        return Result.Success();
    }
}
```

```csharp
// Register in Program.cs
builder.Services.AddScoped<IMyService, MyService>();
```

### 3. New Controller

```csharp
// Controllers/MyController.cs
[Authorize(Roles = AppRoles.Admin)]
public sealed class MyController : Controller
{
    private readonly IMyService _service;
    
    public MyController(IMyService service) => _service = service;
    
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var data = await _service.GetAllAsync();
        return View(data);
    }
}
```

### 4. New ViewModel

```csharp
// Models/ViewModels/MyViewModel.cs
namespace ClubEventWeb.Models.ViewModels;

public sealed class MyViewModel
{
    [Required]
    [StringLength(100)]
    public string Name { get; set; } = string.Empty;
    
    [Range(1, 1000)]
    public int Quantity { get; set; }
}
```

### 5. New View

```
Views/My/
├── Index.cshtml
├── Create.cshtml
├── Edit.cshtml
└── _ViewImports.cshtml (optional, for local imports)
```

## Running Tests Locally

### Unit Tests Only (Fast)
```bash
dotnet test ClubEventWeb.Tests/ClubEventWeb.Tests.csproj --filter "FullyQualifiedName~Unit" -c Release
```

### Integration Tests (Requires Docker)
```bash
# Start SQL Server container
docker run -d --name test-sql \
  -e ACCEPT_EULA=Y -e SA_PASSWORD="Test@1234" \
  -p 1433:1433 \
  mcr.microsoft.com/mssql/server:2022-latest

# Wait for SQL Server to be ready (~30s)
# Then run integration tests
dotnet test ClubEventWeb.Tests/ClubEventWeb.Tests.csproj --filter "FullyQualifiedName~Integration" -c Release

# Cleanup
docker stop test-sql && docker rm test-sql
```

### All Tests with Coverage
```bash
dotnet test ClubEventWeb.Tests/ClubEventWeb.Tests.csproj -c Release \
  --collect:"XPlat Code Coverage" \
  --logger "console;verbosity=detailed"

# Generate HTML report
dotnet tool install -g dotnet-reportgenerator-globaltool
reportgenerator \
  -reports:"ClubEventWeb.Tests/TestResults/**/coverage.cobertura.xml" \
  -targetdir:"coveragereport" \
  -reporttypes:Html
```

### Debug Tests in VS Code
```json
// .vscode/launch.json
{
  "configurations": [
    {
      "name": "Debug Tests",
      "type": "coreclr",
      "request": "launch",
      "preLaunchTask": "build",
      "program": "dotnet",
      "args": [
        "test",
        "ClubEventWeb.Tests/ClubEventWeb.Tests.csproj",
        "--filter",
        "FullyQualifiedName~EventsControllerTests.Index_ReturnsViewWithEventsDashboard",
        "--no-build"
      ],
      "cwd": "${workspaceFolder}"
    }
  ]
}
```

## Database Seeding

### Development Seed Data

```csharp
// Program.cs - in development environment
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var services = scope.ServiceProvider;
    
    await SeedData.InitializeAsync(services);
}
```

```csharp
// Data/SeedData.cs
public static class SeedData
{
    public static async Task InitializeAsync(IServiceProvider services)
    {
        var userManager = services.GetRequiredService<UserManager<IdentityUser>>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        var eventDb = services.GetRequiredService<ClubEventDbContext>();
        
        // Create roles
        foreach (var role in new[] { AppRoles.Admin, AppRoles.CheckIn, AppRoles.Student })
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }
        
        // Create test users...
    }
}
```

## Debugging Tips

### Common Issues

| Issue | Debug Steps |
|-------|-------------|
| Migration fails | Check connection string, DB exists, user permissions |
| Email not sending | Check `/health/ready`, verify SMTP creds, check firewall |
| QR code broken | Verify attendee has valid `CheckInToken`, not cancelled |
| Login fails | Check Identity tables, password hash, lockout status |
| Health check fails | Check `/health` vs `/health/ready`, review logs |

### Useful Debug Endpoints

```bash
# Health checks
curl http://localhost:5000/health
curl http://localhost:5000/health/ready

# View logs
tail -f logs/clubevent-$(date +%Y%m%d).txt

# Database queries
dotnet ef migrations list --context ClubEventDbContext
dotnet ef migrations list --context AuthDbContext
```

### Logging

```csharp
// In controllers/services - use structured logging
_logger.LogInformation("User {UserId} registered for event {EventId}", userId, eventId);
_logger.LogWarning("Email send failed for {Email}: {Error}", email, ex.Message);
_logger.LogError(ex, "Failed to process registration for event {EventId}", eventId);
```

## Useful Commands

```bash
# Project management
dotnet sln add ClubEventWeb/ClubEventWeb.csproj
dotnet sln add ClubEventWeb.Tests/ClubEventWeb.Tests.csproj

# NuGet packages
dotnet add ClubEventWeb/ClubEventWeb.csproj package Microsoft.EntityFrameworkCore.SqlServer
dotnet add ClubEventWeb.Tests/ClubEventWeb.Tests.csproj package xunit

# EF Core tools
dotnet tool install --global dotnet-ef
dotnet ef migrations add MigrationName --context ClubEventDbContext --output-dir Migrations/ClubEvent
dotnet ef database update --context ClubEventDbContext

# Formatting
dotnet format ClubEventWeb/ClubEventWeb.csproj
dotnet format ClubEventWeb/ClubEventWeb.csproj --verify-no-changes

# Build & Run
dotnet build ClubEventWeb/ClubEventWeb.csproj -c Release
dotnet run --project ClubEventWeb/ClubEventWeb.csproj --environment Development

# Docker
docker build -t clubeventweb .
docker-compose up --build
docker-compose down -v  # Clean volumes

# Publish
dotnet publish ClubEventWeb/ClubEventWeb.csproj -c Release -o ./publish
```

## Extending the Application

### Adding a New Role

1. Add to `AppRoles.cs`:
   ```csharp
   public const string NewRole = "NewRole";
   ```

2. Update authorization:
   ```csharp
   [Authorize(Roles = AppRoles.Admin + "," + AppRoles.NewRole)]
   ```

3. Add to SetupAdmin if needed

4. Update UI navigation

### Adding OAuth/External Login

```csharp
// Program.cs
builder.Services.AddAuthentication()
    .AddGoogle(options =>
    {
        options.ClientId = config["Auth:Google:ClientId"];
        options.ClientSecret = config["Auth:Google:ClientSecret"];
    })
    .AddMicrosoftAccount(options =>
    {
        options.ClientId = config["Auth:Microsoft:ClientId"];
        options.ClientSecret = config["Auth:Microsoft:ClientSecret"];
    });
```

### Adding SignalR for Real-time Updates

```csharp
// Hubs/EventHub.cs
public class EventHub : Hub
{
    public async Task JoinEventGroup(int eventId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"event_{eventId}");
    }
}

// Program.cs
builder.Services.AddSignalR();
app.MapHub<EventHub>("/hubs/event");
```

### Adding API Controllers

```csharp
// Controllers/Api/EventsApiController.cs
[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = AppRoles.Admin)]
public class EventsApiController : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IEnumerable<EventDto>>> GetEvents()
    {
        // Return DTOs, not entities
    }
}
```

## Troubleshooting Build Issues

| Error | Solution |
|-------|----------|
| `CS8600/CS8602/CS8604` nullable warnings | Add `?` or handle null, don't use `!` |
| `Could not load file or assembly` | Clear `bin`/`obj`, `dotnet restore` |
| `Login failed for user` | Check SQL auth mode, connection string, firewall |
| `The database is not up to date` | Run `dotnet ef database update` |
| `Port already in use` | Change `ASPNETCORE_URLS` or kill process |
| `Docker build fails` | Check `.dockerignore`, context path |

## Performance Profiling

```bash
# CPU profiling
dotnet trace collect --process-id $(pgrep -f ClubEventWeb) --providers Microsoft-DotNETCore-SampleProfiler

# Memory profiling
dotnet-dump collect --process-id $(pgrep -f ClubEventWeb)
dotnet-dump analyze <dump-file>

# BenchmarkDotNet for microbenchmarks
dotnet add package BenchmarkDotNet
```

## Code Review Checklist

- [ ] Nullable reference types handled correctly
- [ ] Async/await used properly (no `.Result`/`.Wait()`)
- [ ] CancellationToken passed through
- [ ] Validation on all inputs
- [ ] Authorization attributes present
- [ ] Anti-forgery tokens on POST
- [ ] Logging at appropriate levels
- [ ] Unit tests for new logic
- [ ] Integration tests for new endpoints
- [ ] No hardcoded strings (use constants)
- [ ] Configuration via Options pattern
- [ ] No secrets in code
- [ ] EF Core queries optimized (no N+1)
- [ ] Transactions for multi-step operations