using System.Net;
using System.Net.Sockets;
using ClubEventWeb.Models;
using ClubEventWeb.Options;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace ClubEventWeb.Services;

public class SmtpEventEmailService : IEventEmailService
{
    private readonly EmailSmtpOptions _options;
    private readonly ILogger<SmtpEventEmailService> _logger;

    public SmtpEventEmailService(IOptions<EmailSmtpOptions> options, ILogger<SmtpEventEmailService> logger)
    {
        _options = options.Value;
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

        return SendAsync(attendee.Email, subject,
            $"<p>Xin chào {WebUtility.HtmlEncode(attendee.FullName)},</p>" +
            $"<p>{WebUtility.HtmlEncode(status)}</p>" +
            $"<p><strong>Sự kiện:</strong> {WebUtility.HtmlEncode(clubEvent.Title)}<br>" +
            $"<strong>Thời gian:</strong> {clubEvent.EventDate:dd/MM/yyyy HH:mm}<br>" +
            $"<strong>Địa điểm:</strong> {WebUtility.HtmlEncode(clubEvent.Location)}</p>",
            cancellationToken);
    }

    public Task<bool> SendWaitlistPromotionAsync(Attendee attendee, Event clubEvent, CancellationToken cancellationToken = default)
    {
        var body = $"<p>Xin chào {WebUtility.HtmlEncode(attendee.FullName)},</p>" +
            $"<p>Đã có chỗ trống và bạn được chuyển từ danh sách chờ sang danh sách tham dự.</p>" +
            $"<p><strong>Sự kiện:</strong> {WebUtility.HtmlEncode(clubEvent.Title)}<br>" +
            $"<strong>Thời gian:</strong> {clubEvent.EventDate:dd/MM/yyyy HH:mm}<br>" +
            $"<strong>Địa điểm:</strong> {WebUtility.HtmlEncode(clubEvent.Location)}</p>";

        return SendAsync(attendee.Email, $"Bạn đã được xác nhận tham dự: {clubEvent.Title}", body, cancellationToken);
    }

    protected virtual async Task<bool> SendAsync(string recipient, string subject, string htmlBody, CancellationToken cancellationToken)
    {
        if (!int.TryParse(_options.Port.ToString(), out var port) || port is < 1 or > 65535)
        {
            _logger.LogError("Email SMTP port is invalid.");
            return false;
        }

        if (string.IsNullOrWhiteSpace(_options.Username)
            || string.IsNullOrWhiteSpace(_options.AppPassword)
            || string.IsNullOrWhiteSpace(_options.FromAddress))
        {
            _logger.LogError("Email is not configured. Set Email:Smtp:Username, Email:Smtp:AppPassword, and Email:Smtp:FromAddress using secret configuration.");
            return false;
        }

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(_options.FromName, _options.FromAddress));
        message.To.Add(MailboxAddress.Parse(recipient));
        message.Subject = subject;
        message.Body = new BodyBuilder { HtmlBody = htmlBody }.ToMessageBody();

        using var client = new SmtpClient();
        try
        {
            var secureSocketOptions = _options.UseStartTls ? SecureSocketOptions.StartTls : SecureSocketOptions.Auto;
            await client.ConnectAsync(_options.Host, port, secureSocketOptions, cancellationToken);
            await client.AuthenticateAsync(_options.Username, _options.AppPassword, cancellationToken);
            await client.SendAsync(message, cancellationToken);
            await client.DisconnectAsync(true, cancellationToken);
            _logger.LogInformation("Email sent successfully to {Recipient}", recipient);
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
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Email sending to {Recipient} was cancelled.", recipient);
            return false;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Unexpected error sending email to {Recipient}.", recipient);
            return false;
        }
    }
}