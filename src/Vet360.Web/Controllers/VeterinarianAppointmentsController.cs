using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Vet360.Web.Authorization;
using Vet360.Web.Models.Enums;
using Vet360.Web.Models.ViewModels;
using Vet360.Web.Services;

namespace Vet360.Web.Controllers;

[Authorize(Roles = RoleNames.Veterinarian)]
public sealed class VeterinarianAppointmentsController(IAppointmentService appointments) : Controller
{
    [HttpGet] public async Task<IActionResult> Index(AppointmentStatus? status, string? view)
    {
        var items = await appointments.ListAsync(Actor(), new AppointmentFilter(null, null, null, status));
        var now = DateTimeOffset.UtcNow;
        items = view switch { "today" => items.Where(x => TimeZoneInfo.ConvertTimeBySystemTimeZoneId(x.StartUtc, "Europe/Istanbul").Date == TimeZoneInfo.ConvertTimeBySystemTimeZoneId(now, "Europe/Istanbul").Date).ToList(), "upcoming" => items.Where(x => x.StartUtc > now).ToList(), "past" => items.Where(x => x.StartUtc <= now).ToList(), _ => items };
        return View(new AppointmentListViewModel { Status = status, Appointments = items });
    }
    [HttpGet] public async Task<IActionResult> Details(int id) { var item = await appointments.GetAsync(Actor(), id); return item is null ? NotFound() : View(item); }
    [HttpPost, ValidateAntiForgeryToken] public Task<IActionResult> Approve(int id) => Change(id, AppointmentStatus.Approved, "Randevu onaylandı.");
    [HttpPost, ValidateAntiForgeryToken] public Task<IActionResult> Reject(int id) => Change(id, AppointmentStatus.Rejected, "Randevu reddedildi.");
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Complete(ExaminationCreateViewModel model) { if (!ModelState.IsValid) { TempData["Error"] = "Muayene notu zorunludur."; return RedirectToAction(nameof(Details), new { id = model.AppointmentId }); } var result = await appointments.CompleteAsync(Actor(), model.AppointmentId, model.Notes); TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded ? "Muayene kaydı oluşturuldu." : result.Error; return RedirectToAction(nameof(Details), new { id = model.AppointmentId }); }
    private async Task<IActionResult> Change(int id, AppointmentStatus status, string success) { var result = await appointments.ChangeStatusAsync(Actor(), id, status); TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded ? success : result.Error; return RedirectToAction(nameof(Details), new { id }); }
    private AppointmentActor Actor() => new(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new InvalidOperationException(), RoleNames.Veterinarian);
}
