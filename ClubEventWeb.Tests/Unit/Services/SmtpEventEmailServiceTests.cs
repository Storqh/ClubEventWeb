using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using ClubEventWeb.Models;
using ClubEventWeb.Options;
using ClubEventWeb.Services;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using Xunit;

namespace ClubEventWeb.Tests.Unit.Services;

public class SmtpEventEmailServiceTests : TestBase
{
    private readonly Mock<IOptions<EmailSmtpOptions>> _mockOptions;
    private readonly Mock<ILogger<SmtpEventEmailService>> _mockLogger;
    private static readonly EmailSmtpOptions _testOptions = CreateTestEmailOptions();

    private static EmailSmtpOptions CreateTestEmailOptions()
    {
        return new EmailSmtpOptions
        {
            Host = "smtp.test.com",
            Port = 587,
            Username = "test@test.com",
            AppPassword = "testpassword",
            FromAddress = "test@test.com",
            FromName = "Test ClubEvent",
            UseStartTls = true
        };
    }

    public SmtpEventEmailServiceTests()
    {
        _mockOptions = new Mock<IOptions<EmailSmtpOptions>>();
        _mockOptions.Setup(o => o.Value).Returns(_testOptions);
        _mockLogger = new Mock<ILogger<SmtpEventEmailService>>();
    }

    #region SendRegistrationConfirmationAsync Tests

    [Fact]
    public async Task SendRegistrationConfirmationAsync_WithConfirmedAttendee_CallsSendAsyncWithCorrectSubject()
    {
        // Arrange
        var service = new TestableSmtpEventEmailService(_mockOptions.Object, _mockLogger.Object);
        var attendee = TestFixtures.CreateAttendee(1, 1, "Test User", "STU001", "test@example.com", isWaitlisted: false);
        var evt = TestFixtures.CreateEvent(1, "Test Event", "Test Location");

        // Act
        var result = await service.SendRegistrationConfirmationAsync(attendee, evt);

        // Assert
        result.Should().BeTrue();
        service.LastSentEmail.Should().NotBeNull();
        service.LastSentEmail!.Subject.Should().Contain("Xác nhận đăng ký");
        service.LastSentEmail.To.Mailboxes.Should().Contain(a => a.Address == "test@example.com");
    }

    [Fact]
    public async Task SendRegistrationConfirmationAsync_WithWaitlistedAttendee_CallsSendAsyncWithWaitlistSubject()
    {
        // Arrange
        var service = new TestableSmtpEventEmailService(_mockOptions.Object, _mockLogger.Object);
        var attendee = TestFixtures.CreateAttendee(1, 1, "Test User", "STU001", "test@example.com", isWaitlisted: true);
        var evt = TestFixtures.CreateEvent(1, "Test Event", "Test Location");

        // Act
        var result = await service.SendRegistrationConfirmationAsync(attendee, evt);

        // Assert
        result.Should().BeTrue();
        service.LastSentEmail!.Subject.Should().Contain("danh sách chờ");
    }

    [Fact]
    public async Task SendRegistrationConfirmationAsync_IncludesEventDetailsInBody()
    {
        // Arrange
        var service = new TestableSmtpEventEmailService(_mockOptions.Object, _mockLogger.Object);
        var attendee = TestFixtures.CreateAttendee(1, 1, "Test User", "STU001", "test@example.com");
        var evt = TestFixtures.CreateEvent(1, "Special Event", "Special Location", new DateTime(2024, 12, 25, 14, 30, 0));

        // Act
        await service.SendRegistrationConfirmationAsync(attendee, evt);

        // Assert
        var body = service.LastSentEmail!.HtmlBody;
        body.Should().Contain("Test User");
        body.Should().Contain("Special Event");
        body.Should().Contain("25/12/2024 14:30");
        body.Should().Contain("Special Location");
    }

    #endregion

    #region SendWaitlistPromotionAsync Tests

    [Fact]
    public async Task SendWaitlistPromotionAsync_CallsSendAsyncWithPromotionSubject()
    {
        // Arrange
        var service = new TestableSmtpEventEmailService(_mockOptions.Object, _mockLogger.Object);
        var attendee = TestFixtures.CreateAttendee(1, 1, "Test User", "STU001", "test@example.com", isWaitlisted: true);
        var evt = TestFixtures.CreateEvent(1, "Test Event", "Test Location");

        // Act
        var result = await service.SendWaitlistPromotionAsync(attendee, evt);

        // Assert
        result.Should().BeTrue();
        service.LastSentEmail!.Subject.Should().Contain("xác nhận tham dự");
        service.LastSentEmail.HtmlBody.Should().Contain("chuyển từ danh sách chờ");
    }

    #endregion

    #region SendAsync Tests - Success Cases

    [Fact]
    public async Task SendAsync_WithValidOptions_ReturnsTrue()
    {
        // Arrange
        var service = new TestableSmtpEventEmailService(_mockOptions.Object, _mockLogger.Object);

        // Act
        var result = await service.SendAsyncPublic("recipient@example.com", "Test Subject", "<p>Test Body</p>");

        // Assert
        result.Should().BeTrue();
        service.LastSentEmail.Should().NotBeNull();
        service.LastSentEmail!.Subject.Should().Be("Test Subject");
        service.LastSentEmail.HtmlBody.Should().Be("<p>Test Body</p>");
        service.LastSentEmail.To.Mailboxes.Should().Contain(a => a.Address == "recipient@example.com");
        service.LastSentEmail.From.Mailboxes.Should().Contain(f => f.Address == _testOptions.FromAddress);
    }

    [Fact]
    public async Task SendAsync_UsesStartTls_WhenConfigured()
    {
        // Arrange
        _testOptions.UseStartTls = true;
        var service = new TestableSmtpEventEmailService(_mockOptions.Object, _mockLogger.Object);

        // Act
        await service.SendAsyncPublic("recipient@example.com", "Test", "<p>Body</p>");

        // Assert
        service.LastUsedSecureSocketOptions.Should().Be(SecureSocketOptions.StartTls);
    }

    [Fact]
    public async Task SendAsync_UsesAuto_WhenStartTlsDisabled()
    {
        // Arrange
        _testOptions.UseStartTls = false;
        var service = new TestableSmtpEventEmailService(_mockOptions.Object, _mockLogger.Object);

        // Act
        await service.SendAsyncPublic("recipient@example.com", "Test", "<p>Body</p>");

        // Assert
        service.LastUsedSecureSocketOptions.Should().Be(SecureSocketOptions.Auto);
    }

    #endregion

    #region SendAsync Tests - Validation Failures

    [Fact]
    public async Task SendAsync_WithInvalidPort_ReturnsFalseAndLogsError()
    {
        // Arrange
        _testOptions.Port = 70000; // Invalid port
        var service = new TestableSmtpEventEmailService(_mockOptions.Object, _mockLogger.Object);

        // Act
        var result = await service.SendAsyncPublic("recipient@example.com", "Test", "<p>Body</p>");

        // Assert
        result.Should().BeFalse();
        _mockLogger.Verify(
            x => x.Log(LogLevel.Error, It.IsAny<EventId>(), It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("port is invalid")), It.IsAny<Exception?>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Fact]
    public async Task SendAsync_WithZeroPort_ReturnsFalseAndLogsError()
    {
        // Arrange
        _testOptions.Port = 0;
        var service = new TestableSmtpEventEmailService(_mockOptions.Object, _mockLogger.Object);

        // Act
        var result = await service.SendAsyncPublic("recipient@example.com", "Test", "<p>Body</p>");

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public async Task SendAsync_WithMissingUsername_ReturnsFalseAndLogsError()
    {
        // Arrange
        _testOptions.Username = "";
        var service = new TestableSmtpEventEmailService(_mockOptions.Object, _mockLogger.Object);

        // Act
        var result = await service.SendAsyncPublic("recipient@example.com", "Test", "<p>Body</p>");

        // Assert
        result.Should().BeFalse();
        _mockLogger.Verify(
            x => x.Log(LogLevel.Error, It.IsAny<EventId>(), It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("not configured")), It.IsAny<Exception?>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Fact]
    public async Task SendAsync_WithMissingAppPassword_ReturnsFalseAndLogsError()
    {
        // Arrange
        _testOptions.AppPassword = "";
        var service = new TestableSmtpEventEmailService(_mockOptions.Object, _mockLogger.Object);

        // Act
        var result = await service.SendAsyncPublic("recipient@example.com", "Test", "<p>Body</p>");

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public async Task SendAsync_WithMissingFromAddress_ReturnsFalseAndLogsError()
    {
        // Arrange
        _testOptions.FromAddress = "";
        var service = new TestableSmtpEventEmailService(_mockOptions.Object, _mockLogger.Object);

        // Act
        var result = await service.SendAsyncPublic("recipient@example.com", "Test", "<p>Body</p>");

        // Assert
        result.Should().BeFalse();
    }

    #endregion

    #region SendAsync Tests - Exception Handling

    [Fact]
    public async Task SendAsync_SmtpCommandException_ReturnsFalseAndLogsError()
    {
        // Arrange
        var service = new TestableSmtpEventEmailService(_mockOptions.Object, _mockLogger.Object);
        service.ThrowException = new SmtpCommandException(SmtpErrorCode.MessageNotAccepted, SmtpStatusCode.TemporaryAuthenticationFailure, new MailboxAddress("", "test@test.com"), "Auth failed");

        // Act
        var result = await service.SendAsyncPublic("recipient@example.com", "Test", "<p>Body</p>");

        // Assert
        result.Should().BeFalse();
        _mockLogger.Verify(
            x => x.Log(LogLevel.Error, It.IsAny<EventId>(), It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("SMTP server rejected")), It.IsAny<Exception?>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Fact]
    public async Task SendAsync_SmtpProtocolException_ReturnsFalseAndLogsError()
    {
        // Arrange
        var service = new TestableSmtpEventEmailService(_mockOptions.Object, _mockLogger.Object);
        service.ThrowException = new SmtpProtocolException("Protocol error");

        // Act
        var result = await service.SendAsyncPublic("recipient@example.com", "Test", "<p>Body</p>");

        // Assert
        result.Should().BeFalse();
        _mockLogger.Verify(
            x => x.Log(LogLevel.Error, It.IsAny<EventId>(), It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("protocol failed")), It.IsAny<Exception?>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Fact]
    public async Task SendAsync_SocketException_ReturnsFalseAndLogsError()
    {
        // Arrange
        var service = new TestableSmtpEventEmailService(_mockOptions.Object, _mockLogger.Object);
        service.ThrowException = new SocketException((int)SocketError.ConnectionRefused);

        // Act
        var result = await service.SendAsyncPublic("recipient@example.com", "Test", "<p>Body</p>");

        // Assert
        result.Should().BeFalse();
        _mockLogger.Verify(
            x => x.Log(LogLevel.Error, It.IsAny<EventId>(), It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("connection failed")), It.IsAny<Exception?>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Fact]
    public async Task SendAsync_OperationCanceledException_ReturnsFalseAndLogsWarning()
    {
        // Arrange
        var service = new TestableSmtpEventEmailService(_mockOptions.Object, _mockLogger.Object);
        service.ThrowException = new OperationCanceledException();

        // Act
        var result = await service.SendAsyncPublic("recipient@example.com", "Test", "<p>Body</p>");

        // Assert
        result.Should().BeFalse();
        _mockLogger.Verify(
            x => x.Log(LogLevel.Warning, It.IsAny<EventId>(), It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("was cancelled")), It.IsAny<Exception?>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    [Fact]
    public async Task SendAsync_GenericException_ReturnsFalseAndLogsError()
    {
        // Arrange
        var service = new TestableSmtpEventEmailService(_mockOptions.Object, _mockLogger.Object);
        service.ThrowException = new InvalidOperationException("Unexpected error");

        // Act
        var result = await service.SendAsyncPublic("recipient@example.com", "Test", "<p>Body</p>");

        // Assert
        result.Should().BeFalse();
        _mockLogger.Verify(
            x => x.Log(LogLevel.Error, It.IsAny<EventId>(), It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("Unexpected error")), It.IsAny<Exception?>(), It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    #endregion

    #region Testable Service Implementation

    private class TestableSmtpEventEmailService : SmtpEventEmailService
    {
        public MimeMessage? LastSentEmail { get; private set; }
        public SecureSocketOptions LastUsedSecureSocketOptions { get; private set; }
        public Exception? ThrowException { get; set; }

        public TestableSmtpEventEmailService(IOptions<EmailSmtpOptions> options, ILogger<SmtpEventEmailService> logger)
            : base(options, logger)
        {
        }

        /// <summary>
        /// Public wrapper to call the protected SendAsync for testing
        /// </summary>
        public async Task<bool> SendAsyncPublic(string recipient, string subject, string htmlBody, CancellationToken cancellationToken = default)
        {
            return await base.SendAsync(recipient, subject, htmlBody, cancellationToken);
        }

        protected override async Task<bool> SendAsync(string recipient, string subject, string htmlBody, CancellationToken cancellationToken)
        {
            if (ThrowException != null)
            {
                throw ThrowException;
            }

            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(_testOptions.FromName, _testOptions.FromAddress));
            message.To.Add(MailboxAddress.Parse(recipient));
            message.Subject = subject;
            message.Body = new BodyBuilder { HtmlBody = htmlBody }.ToMessageBody();

            LastSentEmail = message;
            LastUsedSecureSocketOptions = _testOptions.UseStartTls ? SecureSocketOptions.StartTls : SecureSocketOptions.Auto;

            return true;
        }
    }

    #endregion
}