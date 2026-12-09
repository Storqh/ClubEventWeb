using System.Security.Cryptography;
using System.Text;
using ClubEventWeb.Models;
using ClubEventWeb.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using QRCoder;

[Authorize(Roles = AppRoles.Admin + "," + AppRoles.CheckIn)]
public class EventsController : Controller
{
    private readonly ClubEventDbContext _context;
    private readonly IEventEmailService _emailService;

    public EventsController(ClubEventDbContext context, IEventEmailService emailService)
    {
        _context = context;
        _emailService = emailService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? search, DateTime? from, DateTime? to, string? status)
    {
        var query = _context.Events.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(e => e.Title.Contains(term) || e.Location.Contains(term) || (e.Description != null && e.Description.Contains(term)));
        }
        if (from.HasValue)
        {
            query = query.Where(e => e.EventDate.Date >= from.Value.Date);
        }
        if (to.HasValue)
        {
            query = query.Where(e => e.EventDate.Date <= to.Value.Date);
        }
        if (string.Equals(status, "active", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(e => e.IsActive);
        }
        else if (string.Equals(status, "closed", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(e => !e.IsActive);
        }

        var dashboard = new EventsDashboardViewModel
        {
            Events = await query.OrderBy(e => e.EventDate).ToListAsync(),
            Search = search,
            From = from,
            To = to,
            Status = status,
            TotalEvents = await _context.Events.CountAsync(),
            ActiveEvents = await _context.Events.CountAsync(e => e.IsActive),
            Registrations = await _context.Attendees.CountAsync(a => !a.IsCancelled && !a.IsWaitlisted),
            CheckedIn = await _context.Attendees.CountAsync(a => !a.IsCancelled && !a.IsWaitlisted && a.IsCheckedIn)
        };
        return View(dashboard);
    }

    [HttpGet]
    public async Task<IActionResult> Calendar(int? year, int? month)
    {
        var today = DateTime.Today;
        var selectedYear = year ?? today.Year;
        var selectedMonth = month ?? today.Month;
        if (selectedYear is < 1 or > 9998 || selectedMonth is < 1 or > 12)
        {
            return BadRequest("Tháng hoặc năm không hợp lệ.");
        }

        var monthStart = new DateTime(selectedYear, selectedMonth, 1);
        if (monthStart == DateTime.MinValue)
        {
            return BadRequest("Không thể xem tháng trước thời điểm này.");
        }
        var offset = ((int)monthStart.DayOfWeek + 6) % 7;
        var gridStart = monthStart.AddDays(-offset);
        var gridEnd = gridStart.AddDays(41);
        var events = await _context.Events.AsNoTracking()
            .Where(e => e.EventDate >= gridStart && e.EventDate < gridEnd.AddDays(1))
            .OrderBy(e => e.EventDate)
            .ToListAsync();
        var groupedEvents = events.GroupBy(e => e.EventDate.Date).ToDictionary(group => group.Key, group => (IReadOnlyList<Event>)group.ToArray());
        var days = Enumerable.Range(0, 42).Select(index =>
        {
            var date = gridStart.AddDays(index);
            return new EventCalendarDayViewModel
            {
                Date = date,
                IsCurrentMonth = date.Month == selectedMonth,
                Events = groupedEvents.GetValueOrDefault(date.Date, [])
            };
        }).ToArray();

        return View(new EventCalendarViewModel
        {
            MonthStart = monthStart,
            PreviousMonth = monthStart.AddMonths(-1),
            NextMonth = monthStart.AddMonths(1),
            Days = days
        });
    }

    // GET: Events/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var clubEvent = await _context.Events
            .FirstOrDefaultAsync(m => m.Id == id);
        if (clubEvent == null)
        {
            return NotFound();
        }

        return View(clubEvent);
    }

    // GET: Events/Create
    [Authorize(Roles = AppRoles.Admin)]
    public IActionResult Create()
    {
        return View();
    }

    // POST: Events/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Create([Bind("Id,Title,Description,EventDate,Location,MaxCapacity,IsActive")] Event clubEvent)
    {
        if (ModelState.IsValid)
        {
            _context.Add(clubEvent);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
        return View(clubEvent);
    }

    // GET: Events/Edit/5
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var clubEvent = await _context.Events.FindAsync(id);
        if (clubEvent == null)
        {
            return NotFound();
        }
        return View(clubEvent);
    }

    // POST: Events/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Edit(int id, [Bind("Id,Title,Description,EventDate,Location,MaxCapacity,IsActive")] Event clubEvent)
    {
        if (id != clubEvent.Id)
        {
            return NotFound();
        }

        if (ModelState.IsValid)
        {
            try
            {
                _context.Update(clubEvent);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!EventExists(clubEvent.Id))
                {
                    return NotFound();
                }
                else
                {
                    throw;
                }
            }
            return RedirectToAction(nameof(Index));
        }
        return View(clubEvent);
    }

    // GET: Events/Delete/5
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var clubEvent = await _context.Events
            .FirstOrDefaultAsync(m => m.Id == id);
        if (clubEvent == null)
        {
            return NotFound();
        }

        return View(clubEvent);
    }

    // POST: Events/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var clubEvent = await _context.Events.FindAsync(id);
        if (clubEvent != null)
        {
            _context.Events.Remove(clubEvent);
        }

        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    private bool EventExists(int id)
    {
        return _context.Events.Any(e => e.Id == id);
    }
    // GET: Events/Attendees/5 (Xem danh sách sinh viên đăng ký sự kiện)
    public async Task<IActionResult> Attendees(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var clubEvent = await _context.Events
            .Include(e => e.Attendees.OrderBy(a => a.IsCancelled).ThenBy(a => a.IsWaitlisted).ThenBy(a => a.RegistrationDate))
            .FirstOrDefaultAsync(m => m.Id == id);

        if (clubEvent == null)
        {
            return NotFound();
        }

        return View(clubEvent);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CheckIn(int attendeeId, int eventId)
    {
        var attendee = await _context.Attendees.FirstOrDefaultAsync(a => a.Id == attendeeId && a.EventId == eventId);
        if (attendee == null || attendee.IsCancelled || attendee.IsWaitlisted)
        {
            return NotFound();
        }

        if (!attendee.IsCheckedIn)
        {
            attendee.IsCheckedIn = true;
            attendee.CheckInTime = DateTime.Now;
            await _context.SaveChangesAsync();
        }

        TempData["Success"] = $"Đã điểm danh thành công cho sinh viên: {attendee.FullName}";
        TempData["SuccessEn"] = $"Successfully checked in student: {attendee.FullName}";
        return RedirectToAction(nameof(Attendees), new { id = eventId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("QrPolicy")]
    public async Task<IActionResult> CheckInQr(int eventId, string token)
    {
        var attendee = await _context.Attendees.FirstOrDefaultAsync(a => a.EventId == eventId && a.CheckInToken == token);
        if (attendee == null || attendee.IsCancelled || attendee.IsWaitlisted)
        {
            TempData["Error"] = "Mã QR không hợp lệ hoặc đăng ký đã bị hủy/chờ.";
            TempData["ErrorEn"] = "Invalid QR token or the registration has been cancelled or waitlisted.";
            return RedirectToAction(nameof(Attendees), new { id = eventId });
        }

        if (!attendee.IsCheckedIn)
        {
            attendee.IsCheckedIn = true;
            attendee.CheckInTime = DateTime.Now;
            await _context.SaveChangesAsync();
        }

        TempData["Success"] = $"Đã check-in bằng QR cho {attendee.FullName}.";
        TempData["SuccessEn"] = $"QR check-in completed for {attendee.FullName}.";
        return RedirectToAction(nameof(Attendees), new { id = eventId });
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> QrCode(string token)
    {
        if (string.IsNullOrWhiteSpace(token) || !await _context.Attendees.AnyAsync(a => a.CheckInToken == token && !a.IsCancelled && !a.IsWaitlisted))
        {
            return NotFound();
        }

        using var qrGenerator = new QRCodeGenerator();
        using var qrData = qrGenerator.CreateQrCode(token, QRCodeGenerator.ECCLevel.Q);
        var svg = new SvgQRCode(qrData).GetGraphic(8);
        return Content(svg, "image/svg+xml", Encoding.UTF8);
    }

    [HttpGet]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> ExportAttendees(int id)
    {
        var clubEvent = await _context.Events.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id);
        if (clubEvent == null)
        {
            return NotFound();
        }

        var attendees = await _context.Attendees.AsNoTracking()
            .Where(a => a.EventId == id)
            .OrderBy(a => a.RegistrationDate)
            .ToListAsync();
        var csv = new StringBuilder();
        csv.AppendLine("Ho ten,Ma sinh vien,Email,Ngay dang ky,Trang thai,Thoi gian check-in");
        foreach (var attendee in attendees)
        {
            var status = attendee.IsCancelled ? "Da huy" : attendee.IsWaitlisted ? "Danh sach cho" : attendee.IsCheckedIn ? "Da check-in" : "Da dang ky";
            csv.Append(Csv(attendee.FullName)).Append(',')
                .Append(Csv(attendee.StudentId)).Append(',')
                .Append(Csv(attendee.Email)).Append(',')
                .Append(Csv(attendee.RegistrationDate.ToString("yyyy-MM-dd HH:mm:ss"))).Append(',')
                .Append(Csv(status)).Append(',')
                .Append(Csv(attendee.CheckInTime?.ToString("yyyy-MM-dd HH:mm:ss") ?? string.Empty)).AppendLine();
        }

        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
        var safeTitle = string.Concat(clubEvent.Title.Where(char.IsLetterOrDigit)).Trim();
        return File(bytes, "text/csv; charset=utf-8", $"attendees-{safeTitle}-{id}.csv");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> CancelRegistration(int attendeeId, int eventId)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var attendee = await _context.Attendees.FirstOrDefaultAsync(a => a.Id == attendeeId && a.EventId == eventId);
        var clubEvent = await _context.Events.FirstOrDefaultAsync(e => e.Id == eventId);
        if (attendee == null || clubEvent == null)
        {
            return NotFound();
        }
        if (attendee.IsCancelled)
        {
            return RedirectToAction(nameof(Attendees), new { id = eventId });
        }

        attendee.IsCancelled = true;
        Attendee? promoted = null;
        var admittedCount = await _context.Attendees.CountAsync(a => a.EventId == eventId && !a.IsCancelled && !a.IsWaitlisted);
        if (clubEvent.MaxCapacity == 0 || admittedCount < clubEvent.MaxCapacity)
        {
            promoted = await _context.Attendees
                .Where(a => a.EventId == eventId && a.IsWaitlisted && !a.IsCancelled)
                .OrderBy(a => a.RegistrationDate)
                .FirstOrDefaultAsync();
            if (promoted != null)
            {
                promoted.IsWaitlisted = false;
            }
        }

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        TempData["Success"] = promoted == null
            ? $"Đã hủy đăng ký của {attendee.FullName}."
            : $"Đã hủy đăng ký của {attendee.FullName} và chuyển {promoted.FullName} khỏi danh sách chờ.";
        TempData["SuccessEn"] = promoted == null
            ? $"Registration for {attendee.FullName} was cancelled."
            : $"Registration for {attendee.FullName} was cancelled and {promoted.FullName} was promoted from the waitlist.";
        if (promoted != null && !await _emailService.SendWaitlistPromotionAsync(promoted, clubEvent))
        {
            TempData["EmailWarning"] = "Đã chuyển người khỏi danh sách chờ nhưng email thông báo chưa gửi được. Vui lòng kiểm tra cấu hình SMTP.";
            TempData["EmailWarningEn"] = "The waitlisted attendee was promoted, but the notification email could not be sent. Check the SMTP configuration.";
        }
        return RedirectToAction(nameof(Attendees), new { id = eventId });
    }

    private static string Csv(string value)
    {
        var firstNonWhitespace = value.FirstOrDefault(character => !char.IsWhiteSpace(character));
        var safeValue = firstNonWhitespace is '=' or '+' or '-' or '@'
            ? "'" + value
            : value;
        return "\"" + safeValue.Replace("\"", "\"\"") + "\"";
    }
}