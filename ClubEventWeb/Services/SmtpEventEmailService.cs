using System.Net;
using System.Net.Sockets;
using ClubEventWeb.Models;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MimeKit;

namespace ClubEventWeb.Services;

public sealed class SmtpEventEmailService : IEventEmailService
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<SmtpEventEmailService> _logger;

    public SmtpEventEmailService(IConfiguration configuration, ILogger<SmtpEventEmailService> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public Task<bool> SendRegistrationConfirmationAsync(Attendee attendee, Event clubEvent, CancellationToken cancellationToken = default)
    {
        var subject = attendee.IsWaitlisted
            ? $"Đã vào danh sách chờ: {clubEvent.Title}"
            : $"Xác nhận đăng ký: {clubEvent.Title}";
        var status = attendee.IsWaitlisted
            ? "Sự kiện hiện đã đủ chỗ. Bạn đã được đưa vào danh sách chờ và chúng tôi sẽ thông báo nếu có chỗ trống."
            : "Đăng ký tham gia của bạn đã được xác nhận.";

        return SendAsync(attendee.Email, subject, $"<p>Xin chào {WebUtility.HtmlEncode(attendee.FullName)},</p><p>{WebUtility.HtmlEncode(status)}</p><p><strong>Sự kiện:</strong> {WebUtility.HtmlEncode(clubEvent.Title)}<br><strong>Thời gian:</strong> {clubEvent.EventDate:dd/MM/yyyy HH:mm}<br><strong>Địa điểm:</strong> {WebUtility.HtmlEncode(clubEvent.Location)}</p>", cancellationToken);
    }

    public Task<bool> SendWaitlistPromotionAsync(Attendee attendee, Event clubEvent, CancellationToken cancellationToken = default)
    {
        var body = $"<p>Xin chào {WebUtility.HtmlEncode(attendee.FullName)},</p><p>Đã có chỗ trống và bạn được chuyển từ danh sách chờ sang danh sách tham dự.</p><p><strong>Sự kiện:</strong> {WebUtility.HtmlEncode(clubEvent.Title)}<br><strong>Thời gian:</strong> {clubEvent.EventDate:dd/MM/yyyy HH:mm}<br><strong>Địa điểm:</strong> {WebUtility.HtmlEncode(clubEvent.Location)}</p>";
        return SendAsync(attendee.Email, $"Bạn đã được xác nhận tham dự: {clubEvent.Title}", body, cancellationToken);
    }

    private async Task<bool> SendAsync(string recipient, string subject, string htmlBody, CancellationToken cancellationToken)
    {
        var host = _configuration["Email:Smtp:Host"] ?? "smtp.gmail.com";
        var portValue = _configuration["Email:Smtp:Port"] ?? "587";
        var username = _configuration["Email:Smtp:Username"];
        var password = _configuration["Email:Smtp:AppPassword"];
        var fromAddress = _configuration["Email:Smtp:FromAddress"] ?? username;
        var fromName = _configuration["Email:Smtp:FromName"] ?? "ClubEvent";

        if (!int.TryParse(portValue, out var port) || port is < 1 or > 65535)
        {
            _logger.LogError("Email SMTP port is invalid.");
            return false;
        }

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(fromAddress))
        {
            _logger.LogError("Email is not configured. Set Email:Smtp:Username, Email:Smtp:AppPassword, and Email:Smtp:FromAddress using secret configuration.");
            return false;
        }

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(fromName, fromAddress));
        message.To.Add(MailboxAddress.Parse(recipient));
        message.Subject = subject;
        message.Body = new BodyBuilder { HtmlBody = htmlBody }.ToMessageBody();

        using var client = new SmtpClient();
        try
        {
            await client.ConnectAsync(host, port, SecureSocketOptions.StartTls, cancellationToken);
            await client.AuthenticateAsync(username, password, cancellationToken);
            await client.SendAsync(message, cancellationToken);
            await client.DisconnectAsync(true, cancellationToken);
            return true;
        }
        catch (SmtpCommandException exception)
        {
            _logger.LogError(exception, "SMTP server rejected the email to {Recipient}.", recipient);
            return false;
        }
        catch (SmtpProtocolException exception)
        {
            _logger.LogError(exception, "SMTP protocol failed while sending an email to {Recipient}.", recipient);
            return false;
        }
        catch (SocketException exception)
        {
            _logger.LogError(exception, "SMTP connection failed while sending an email to {Recipient}.", recipient);
            return false;
        }
        catch (IOException exception)
        {
            _logger.LogError(exception, "SMTP I/O failed while sending an email to {Recipient}.", recipient);
            return false;
        }
    }
}
