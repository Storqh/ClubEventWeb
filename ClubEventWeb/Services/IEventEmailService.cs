using ClubEventWeb.Models;

namespace ClubEventWeb.Services;

public interface IEventEmailService
{
    Task<bool> SendRegistrationConfirmationAsync(Attendee attendee, Event clubEvent, CancellationToken cancellationToken = default);
    Task<bool> SendWaitlistPromotionAsync(Attendee attendee, Event clubEvent, CancellationToken cancellationToken = default);
}
