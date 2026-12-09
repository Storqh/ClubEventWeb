using ClubEventWeb.HealthChecks;
using ClubEventWeb.Models;
using ClubEventWeb.Options;
using ClubEventWeb.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Serilog;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// --- Serilog ---
Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Application", "ClubEventWeb")
    .Enrich.WithEnvironmentName()
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}")
    .WriteTo.File("logs/clubevent-.txt", rollingInterval: RollingInterval.Day, retainedFileCountLimit: 30)
    .CreateLogger();

builder.Host.UseSerilog();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

// --- Email Options with Validation ---
builder.Services.AddOptions<EmailSmtpOptions>()
    .Bind(builder.Configuration.GetSection("Email:Smtp"))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddDbContext<ClubEventDbContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddDbContext<AuthDbContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddIdentity<IdentityUser, IdentityRole>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 12;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
})
    .AddEntityFrameworkStores<AuthDbContext>()
    .AddDefaultTokenProviders();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
});
builder.Services.AddScoped<IEventEmailService, SmtpEventEmailService>();

// --- Rate Limiting ---
builder.Services.AddRateLimiter(options =>
{
    options.AddFixedWindowLimiter("AuthPolicy", opt =>
    {
        opt.PermitLimit = 5;
        opt.Window = TimeSpan.FromMinutes(1);
        opt.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        opt.QueueLimit = 2;
    });
    options.AddFixedWindowLimiter("QrPolicy", opt =>
    {
        opt.PermitLimit = 30;
        opt.Window = TimeSpan.FromMinutes(1);
    });
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
});

// --- Health Checks ---
builder.Services.AddHealthChecks()
    .AddDbContextCheck<ClubEventDbContext>(name: "clubevent-db", tags: ["ready"])
    .AddDbContextCheck<AuthDbContext>(name: "auth-db", tags: ["ready"])
    .AddCheck<EmailConfigurationHealthCheck>("email-config", tags: ["ready"]);

// Configure HSTS
builder.Services.AddHsts(options =>
{
    options.MaxAge = TimeSpan.FromDays(365);
    options.IncludeSubDomains = true;
    options.Preload = true;
});

// Add services to the container.
builder.Services.AddControllersWithViews();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseRateLimiter();

app.UseAuthentication();
app.Use(async (context, next) =>
{
    var mustChangePassword = context.User.HasClaim(AppRoles.MustChangePasswordClaim, "true");
    var requestPath = context.Request.Path.Value;
    var isAllowedPath = string.Equals(requestPath, "/Account/ChangeInitialPassword", StringComparison.OrdinalIgnoreCase)
        || string.Equals(requestPath, "/Account/Logout", StringComparison.OrdinalIgnoreCase)
        || Path.HasExtension(requestPath);

    if (mustChangePassword && !isAllowedPath)
    {
        context.Response.Redirect("/Account/ChangeInitialPassword");
        return;
    }

    await next();
});
app.UseAuthorization();

app.MapStaticAssets();

// Health check endpoints
app.MapHealthChecks("/health");
app.MapHealthChecks("/health/ready", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

try
{
    app.Run();
}
finally
{
    Log.CloseAndFlush();
}