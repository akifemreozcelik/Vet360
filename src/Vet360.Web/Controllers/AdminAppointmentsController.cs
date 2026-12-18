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

[Authorize(Roles = RoleNames.Admin)]
public sealed class AdminAppointmentsController(IAppointmentService appointments, ApplicationDbContext database) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(DateOnly? date, int? veterinarianId, int? serviceId, AppointmentStatus? status)
        => View(new AppointmentListViewModel { Date = date, VeterinarianId = veterinarianId, ServiceId = serviceId, Status = status,
            Appointments = await appointments.ListAsync(Actor(), new(date, veterinarianId, serviceId, status)),
            Veterinarians = await database.Veterinarians.AsNoTracking().OrderBy(x => x.ApplicationUser.FirstName).Select(x => new AppointmentOption(x.Id, x.ApplicationUser.FirstName + " " + x.ApplicationUser.LastName)).ToListAsync(),
            Services = await database.Services.AsNoTracking().OrderBy(x => x.Name).Select(x => new AppointmentOption(x.Id, x.Name)).ToListAsync() });
    [HttpGet] public async Task<IActionResult> Details(int id) { var item = await appointments.GetAsync(Actor(), id); return item is null ? NotFound() : View(item); }
    [HttpPost, ValidateAntiForgeryToken] public Task<IActionResult> Approve(int id) => Change(id, AppointmentStatus.Approved, "Randevu onaylandı.");
    [HttpPost, ValidateAntiForgeryToken] public Task<IActionResult> Reject(int id) => Change(id, AppointmentStatus.Rejected, "Randevu reddedildi.");
    [HttpPost, ValidateAntiForgeryToken] public Task<IActionResult> Cancel(int id) => Change(id, AppointmentStatus.Cancelled, "Randevu iptal edildi.");
    [HttpGet] public async Task<IActionResult> Delete(int id) { var item = await appointments.GetAsync(Actor(), id); return item is null ? NotFound() : View(item); }
    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id) { var result = await appointments.DeleteAsync(Actor(), id); TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded ? "Randevu silindi." : result.Error; return result.Succeeded ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Details), new { id }); }
    private async Task<IActionResult> Change(int id, AppointmentStatus status, string success) { var result = await appointments.ChangeStatusAsync(Actor(), id, status); TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded ? success : result.Error; return RedirectToAction(nameof(Details), new { id }); }
    private AppointmentActor Actor() => new(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new InvalidOperationException(), RoleNames.Admin);
}
