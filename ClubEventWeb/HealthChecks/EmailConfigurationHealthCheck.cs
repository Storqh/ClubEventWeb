using ClubEventWeb.Options;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace ClubEventWeb.HealthChecks;

/// <summary>
/// Health check that validates email SMTP configuration without sending a test email
/// </summary>
public sealed class EmailConfigurationHealthCheck : IHealthCheck
{
    private readonly IOptions<EmailSmtpOptions> _options;

    public EmailConfigurationHealthCheck(IOptions<EmailSmtpOptions> options)
    {
        _options = options;
    }

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var options = _options.Value;
        var errors = new List<string>();

        // Validate required fields
        if (string.IsNullOrWhiteSpace(options.Host))
        {
            errors.Add("SMTP Host is not configured");
        }

        if (options.Port is < 1 or > 65535)
        {
            errors.Add($"SMTP Port {options.Port} is invalid (must be 1-65535)");
        }

        if (string.IsNullOrWhiteSpace(options.Username))
        {
            errors.Add("SMTP Username is not configured");
        }

        if (string.IsNullOrWhiteSpace(options.AppPassword))
        {
            errors.Add("SMTP AppPassword is not configured");
        }

        if (string.IsNullOrWhiteSpace(options.FromAddress))
        {
            errors.Add("SMTP FromAddress is not configured");
        }
        else if (!IsValidEmail(options.FromAddress))
        {
            errors.Add($"SMTP FromAddress '{options.FromAddress}' is not a valid email format");
        }

        if (string.IsNullOrWhiteSpace(options.FromName))
        {
            errors.Add("SMTP FromName is not configured");
        }

        if (errors.Count > 0)
        {
            return Task.FromResult(HealthCheckResult.Unhealthy(
                $"Email configuration invalid: {string.Join("; ", errors)}",
                data: new Dictionary<string, object> { { "errors", errors } }));
        }

        return Task.FromResult(HealthCheckResult.Healthy(
            "Email configuration is valid",
            data: new Dictionary<string, object>
            {
                { "host", options.Host },
                { "port", options.Port },
                { "useStartTls", options.UseStartTls },
                { "fromAddress", options.FromAddress }
            }));
    }

    private static bool IsValidEmail(string email)
    {
        try
        {
            var addr = new System.Net.Mail.MailAddress(email);
            return addr.Address == email;
        }
        catch
        {
            return false;
        }
    }
}