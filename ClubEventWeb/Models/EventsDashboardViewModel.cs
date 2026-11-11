namespace ClubEventWeb.Models;

public sealed class EventsDashboardViewModel
{
    public IReadOnlyList<Event> Events { get; init; } = [];
    public string? Search { get; init; }
    public DateTime? From { get; init; }
    public DateTime? To { get; init; }
    public string? Status { get; init; }
    public int TotalEvents { get; init; }
    public int ActiveEvents { get; init; }
    public int Registrations { get; init; }
    public int CheckedIn { get; init; }
}
