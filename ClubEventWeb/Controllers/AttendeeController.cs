using System.Security.Cryptography;
using ClubEventWeb.Models;
using ClubEventWeb.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

public class AttendeeController : Controller
{
    private readonly ClubEventDbContext _context;
    private readonly IEventEmailService _emailService;
    private readonly UserManager<IdentityUser> _userManager;

    public AttendeeController(ClubEventDbContext context, IEventEmailService emailService, UserManager<IdentityUser> userManager)
    {
        _context = context;
        _emailService = emailService;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index(string? search, DateTime? from, DateTime? to)
    {
        var query = _context.Events.AsNoTracking().Include(e => e.Attendees).Where(e => e.IsActive);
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

        ViewBag.Search = search;
        ViewBag.From = from?.ToString("yyyy-MM-dd");
        ViewBag.To = to?.ToString("yyyy-MM-dd");
        return View(await query.OrderBy(e => e.EventDate).ToListAsync());
    }

    [Authorize(Roles = AppRoles.Student)]
    [HttpGet]
    public async Task<IActionResult> MyEvents()
    {
        var student = await _userManager.GetUserAsync(User);
        if (student?.Email == null)
        {
            return Forbid();
        }

        var previousEmails = (await _userManager.GetClaimsAsync(student))
            .Where(claim => claim.Type == AppRoles.PreviousStudentEmailClaim)
            .Select(claim => claim.Value)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var linkedEmails = previousEmails.Append(student.Email).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        var registrations = await _context.Attendees.AsNoTracking()
            .Include(attendee => attendee.Event)
            .Where(attendee => linkedEmails.Contains(attendee.Email))
            .OrderByDescending(attendee => attendee.RegistrationDate)
            .ToListAsync();
        return View(registrations);
    }

    // 2. GET: Form đăng ký tham gia sự kiện theo EventId
    [HttpGet]
    public async Task<IActionResult> Register(int eventId)
    {
        var clubEvent = await _context.Events
            .Include(e => e.Attendees)
            .FirstOrDefaultAsync(e => e.Id == eventId);

        if (clubEvent == null || !clubEvent.IsActive)
        {
            return NotFound("Sự kiện không tồn tại hoặc đã đóng đăng ký.");
        }

        ViewBag.IsFull = clubEvent.MaxCapacity > 0 && clubEvent.Attendees.Count(a => !a.IsCancelled && !a.IsWaitlisted) >= clubEvent.MaxCapacity;
        var attendee = new Attendee
        {
            EventId = eventId,
            Email = User.IsInRole(AppRoles.Student) ? User.Identity?.Name ?? string.Empty : string.Empty
        };
        ViewBag.EventTitle = clubEvent.Title;
        return View(attendee);
    }

    // 3. POST: Xử lý lưu thông tin đăng ký của sinh viên
    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("AuthPolicy")]
    public async Task<IActionResult> Register([Bind("EventId,FullName,StudentId,Email")] Attendee attendee)
    {
        if (User.IsInRole(AppRoles.Student))
        {
            ModelState.Remove(nameof(attendee.Email));
            attendee.Email = User.Identity?.Name ?? string.Empty;
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var clubEvent = await _context.Events
            .Include(e => e.Attendees)
            .FirstOrDefaultAsync(e => e.Id == attendee.EventId);

        if (clubEvent == null)
        {
            await transaction.RollbackAsync();
            return NotFound();
        }

        if (!clubEvent.IsActive)
        {
            await transaction.RollbackAsync();
            return NotFound("Sự kiện đã đóng đăng ký.");
        }

        var alreadyRegistered = clubEvent.Attendees.Any(a => a.StudentId == attendee.StudentId && !a.IsCancelled);
        if (alreadyRegistered)
        {
            ModelState.AddModelError("StudentId", "Mã sinh viên này đã đăng ký tham gia sự kiện trước đó.");
        }

        if (ModelState.IsValid)
        {
            var activeCount = clubEvent.Attendees.Count(a => !a.IsCancelled && !a.IsWaitlisted);
            attendee.IsWaitlisted = clubEvent.MaxCapacity > 0 && activeCount >= clubEvent.MaxCapacity;
            attendee.RegistrationDate = DateTime.Now;
            attendee.IsCheckedIn = false;
            attendee.CheckInToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

            _context.Attendees.Add(attendee);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            var emailSent = await _emailService.SendRegistrationConfirmationAsync(attendee, clubEvent);
            TempData["EmailSent"] = emailSent;
            TempData["RegistrationWaitlisted"] = attendee.IsWaitlisted;
            return RedirectToAction(nameof(Success), new { id = attendee.Id, token = attendee.CheckInToken });
        }

        await transaction.RollbackAsync();
        ViewBag.EventTitle = clubEvent.Title;
        ViewBag.IsFull = clubEvent.MaxCapacity > 0 && clubEvent.Attendees.Count(a => !a.IsCancelled && !a.IsWaitlisted) >= clubEvent.MaxCapacity;
        return View(attendee);
    }

    // 4. Trang thông báo đăng ký thành công
    [HttpGet]
    public async Task<IActionResult> Success(int id, string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return NotFound();
        }

        var attendee = await _context.Attendees
            .Include(a => a.Event)
            .FirstOrDefaultAsync(a => a.Id == id && a.CheckInToken == token);

        if (attendee == null)
        {
            return NotFound();
        }

        return View(attendee);
    }
}