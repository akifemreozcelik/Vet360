using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Vet360.Web.Authorization;
using Vet360.Web.Data;
using Vet360.Web.Models.Enums;
using Vet360.Web.Models.ViewModels;
using Vet360.Web.Services;

namespace Vet360.Web.Controllers;

[Authorize(Roles = RoleNames.Veterinarian)]
public sealed class VeterinarianAppointmentsController(IAppointmentService appointments, ApplicationDbContext database) : Controller
{
    [HttpGet] public async Task<IActionResult> Index(AppointmentStatus? status, string? view)
    {
        var items = await appointments.ListAsync(Actor(), new AppointmentFilter(null, null, null, status));
        var now = DateTimeOffset.UtcNow;
        items = view switch { "today" => items.Where(x => TimeZoneInfo.ConvertTimeBySystemTimeZoneId(x.StartUtc, "Europe/Istanbul").Date == TimeZoneInfo.ConvertTimeBySystemTimeZoneId(now, "Europe/Istanbul").Date).ToList(), "upcoming" => items.Where(x => x.StartUtc > now).ToList(), "past" => items.Where(x => x.StartUtc <= now).ToList(), _ => items };
        return View(new AppointmentListViewModel { Status = status, Appointments = items });
    }
    [HttpGet]
    public async Task<IActionResult> Calendar(DateOnly? week)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new InvalidOperationException();
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, timeZone).DateTime);
        var selected = week ?? today;
        var weekStart = selected.AddDays(-(((int)selected.DayOfWeek + 6) % 7));
        var availabilities = await database.VeterinarianAvailabilities.AsNoTracking()
            .Where(x => x.Veterinarian.ApplicationUserId == userId && x.Veterinarian.IsActive)
            .OrderBy(x => x.StartTime)
            .Select(x => new { x.DayOfWeek, x.StartTime, x.EndTime })
            .ToListAsync();
        var items = await appointments.ListAsync(Actor());
        var days = Enumerable.Range(0, 7).Select(offset =>
        {
            var date = weekStart.AddDays(offset);
            return new VeterinarianCalendarDayViewModel
            {
                Date = date,
                DayName = TurkishDayName(date.DayOfWeek),
                WorkingHours = availabilities.Where(x => x.DayOfWeek == date.DayOfWeek).Select(x => new VeterinarianCalendarHoursViewModel(x.StartTime, x.EndTime)).ToList(),
                Appointments = items.Where(x => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(x.StartUtc, timeZone).DateTime) == date).OrderBy(x => x.StartUtc).ToList()
            };
        }).ToList();
        return View(new VeterinarianCalendarViewModel { WeekStart = weekStart, Today = today, Days = days });
    }
    [HttpGet] public async Task<IActionResult> Details(int id) { var item = await appointments.GetAsync(Actor(), id); return item is null ? NotFound() : View(item); }
    [HttpPost, ValidateAntiForgeryToken] public Task<IActionResult> Approve(int id) => Change(id, AppointmentStatus.Approved, "Randevu onaylandı.");
    [HttpPost, ValidateAntiForgeryToken] public Task<IActionResult> Reject(int id) => Change(id, AppointmentStatus.Rejected, "Randevu reddedildi.");
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Complete(ExaminationCreateViewModel model) { if (!ModelState.IsValid) { TempData["Error"] = "Muayene notu zorunludur."; return RedirectToAction(nameof(Details), new { id = model.AppointmentId }); } var result = await appointments.CompleteAsync(Actor(), model.AppointmentId, model.Notes); TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded ? "Muayene kaydı oluşturuldu." : result.Error; return RedirectToAction(nameof(Details), new { id = model.AppointmentId }); }
    private async Task<IActionResult> Change(int id, AppointmentStatus status, string success) { var result = await appointments.ChangeStatusAsync(Actor(), id, status); TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded ? success : result.Error; return RedirectToAction(nameof(Details), new { id }); }
    private AppointmentActor Actor() => new(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new InvalidOperationException(), RoleNames.Veterinarian);
    private static string TurkishDayName(DayOfWeek day) => day switch { DayOfWeek.Monday => "Pazartesi", DayOfWeek.Tuesday => "Salı", DayOfWeek.Wednesday => "Çarşamba", DayOfWeek.Thursday => "Perşembe", DayOfWeek.Friday => "Cuma", DayOfWeek.Saturday => "Cumartesi", DayOfWeek.Sunday => "Pazar", _ => string.Empty };
}
