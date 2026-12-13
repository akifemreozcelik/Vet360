using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Vet360.Web.Authorization;
using Vet360.Web.Models.Enums;
using Vet360.Web.Models.ViewModels;
using Vet360.Web.Services;

namespace Vet360.Web.Controllers;

[Authorize(Roles = RoleNames.Member)]
public sealed class MemberAppointmentsController(IAppointmentService appointments) : Controller
{
    [HttpGet] public async Task<IActionResult> Index() => View(new AppointmentListViewModel { Appointments = await appointments.ListAsync(Actor()) });
    [HttpGet] public async Task<IActionResult> Details(int id) { var item = await appointments.GetAsync(Actor(), id); return item is null ? NotFound() : View(item); }
    [HttpGet] public async Task<IActionResult> Create() { var options = await appointments.GetBookingOptionsAsync(UserId()); return View(new AppointmentCreateViewModel { Pets = options.Pets, Services = options.Services }); }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AppointmentCreateViewModel model)
    {
        if (ModelState.IsValid)
        {
            var result = await appointments.CreateAsync(UserId(), model.PetId, model.ServiceId, model.VeterinarianId, model.Date!.Value, model.Time!.Value);
            if (result.Succeeded) { TempData["Success"] = "Randevu talebiniz oluşturuldu."; return RedirectToAction(nameof(Details), new { id = result.AppointmentId }); }
            ModelState.AddModelError(string.Empty, result.Error!);
        }
        var options = await appointments.GetBookingOptionsAsync(UserId()); model.Pets = options.Pets; model.Services = options.Services; return View(model);
    }
    [HttpGet] public async Task<IActionResult> Veterinarians(int serviceId) => Json(await appointments.GetVeterinariansAsync(serviceId));
    [HttpGet] public async Task<IActionResult> Slots(int serviceId, int veterinarianId, DateOnly date) => Json(await appointments.GetAvailableSlotsAsync(serviceId, veterinarianId, date));
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id) { var result = await appointments.ChangeStatusAsync(Actor(), id, AppointmentStatus.Cancelled); TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded ? "Randevu iptal edildi." : result.Error; return RedirectToAction(nameof(Details), new { id }); }
    private string UserId() => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new InvalidOperationException();
    private AppointmentActor Actor() => new(UserId(), RoleNames.Member);
}
