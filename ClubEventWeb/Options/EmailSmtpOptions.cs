using System.ComponentModel.DataAnnotations;

namespace ClubEventWeb.Options;

/// <summary>
/// SMTP Email configuration with validation attributes
/// </summary>
public sealed class EmailSmtpOptions
{
    /// <summary>
    /// SMTP server hostname (e.g., smtp.gmail.com, smtp.sendgrid.net)
    /// </summary>
    [Required(ErrorMessage = "SMTP Host is required")]
    [StringLength(255, MinimumLength = 1, ErrorMessage = "SMTP Host must be between 1 and 255 characters")]
    public string Host { get; set; } = string.Empty;

    /// <summary>
    /// SMTP port (typically 587 for STARTTLS, 465 for SSL, 25 for non-encrypted)
    /// </summary>
    [Required(ErrorMessage = "SMTP Port is required")]
    [Range(1, 65535, ErrorMessage = "SMTP Port must be between 1 and 65535")]
    public int Port { get; set; } = 587;

    /// <summary>
    /// SMTP username (usually the email address or API key)
    /// </summary>
    [Required(ErrorMessage = "SMTP Username is required")]
    [StringLength(255, MinimumLength = 1, ErrorMessage = "SMTP Username must be between 1 and 255 characters")]
    public string Username { get; set; } = string.Empty;

    /// <summary>
    /// SMTP password or app password (never store primary email password)
    /// </summary>
    [Required(ErrorMessage = "SMTP AppPassword is required")]
    [StringLength(255, MinimumLength = 1, ErrorMessage = "SMTP AppPassword must be between 1 and 255 characters")]
    public string AppPassword { get; set; } = string.Empty;

    /// <summary>
    /// Sender email address (must match authenticated sender for most providers)
    /// </summary>
    [Required(ErrorMessage = "From address is required")]
    [EmailAddress(ErrorMessage = "From address must be a valid email address")]
    [StringLength(255, ErrorMessage = "From address must be at most 255 characters")]
    public string FromAddress { get; set; } = string.Empty;

    /// <summary>
    /// Sender display name shown in email clients
    /// </summary>
    [Required(ErrorMessage = "From name is required")]
    [StringLength(100, MinimumLength = 1, ErrorMessage = "From name must be between 1 and 100 characters")]
    public string FromName { get; set; } = string.Empty;

    /// <summary>
    /// Whether to use STARTTLS (explicit TLS on port 587)
    /// </summary>
    public bool UseStartTls { get; set; } = true;
}