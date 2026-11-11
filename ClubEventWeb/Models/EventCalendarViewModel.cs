namespace ClubEventWeb.Models;

public sealed class EventCalendarViewModel
{
    public DateTime MonthStart { get; init; }
    public DateTime PreviousMonth { get; init; }
    public DateTime NextMonth { get; init; }
    public IReadOnlyList<EventCalendarDayViewModel> Days { get; init; } = [];
}

public sealed class EventCalendarDayViewModel
{
    public DateTime Date { get; init; }
    public bool IsCurrentMonth { get; init; }
    public IReadOnlyList<Event> Events { get; init; } = [];
}
