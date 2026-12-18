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
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var item = await appointments.GetAsync(Actor(), id);
        if (item is null) return NotFound();
        if (item.Status != AppointmentStatus.Pending) return BadRequest();
        var local = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(item.StartUtc, "Europe/Istanbul");
        var options = await appointments.GetBookingOptionsAsync(UserId());
        return View(new AppointmentCreateViewModel { PetId = item.PetId, ServiceId = item.ServiceId,
            VeterinarianId = item.VeterinarianId, Date = DateOnly.FromDateTime(local.DateTime),
            Time = TimeOnly.FromDateTime(local.DateTime), Pets = options.Pets, Services = options.Services,
            Veterinarians = await appointments.GetVeterinariansAsync(item.ServiceId) });
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, AppointmentCreateViewModel model)
    {
        if (ModelState.IsValid)
        {
            var result = await appointments.UpdateAsync(Actor(), id, model.PetId, model.ServiceId,
                model.VeterinarianId, model.Date!.Value, model.Time!.Value);
            if (result.Succeeded) { TempData["Success"] = "Randevu güncellendi."; return RedirectToAction(nameof(Details), new { id }); }
            ModelState.AddModelError(string.Empty, result.Error!);
        }
        var options = await appointments.GetBookingOptionsAsync(UserId()); model.Pets = options.Pets;
        model.Services = options.Services; model.Veterinarians = model.ServiceId > 0
            ? await appointments.GetVeterinariansAsync(model.ServiceId) : [];
        return View(model);
    }
    [HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await appointments.GetAsync(Actor(), id);
        return item is null ? NotFound() : View(item);
    }
    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var result = await appointments.DeleteAsync(Actor(), id);
        if (!result.Succeeded) { TempData["Error"] = result.Error; return RedirectToAction(nameof(Details), new { id }); }
        TempData["Success"] = "Randevu silindi."; return RedirectToAction(nameof(Index));
    }
    [HttpGet] public async Task<IActionResult> Veterinarians(int serviceId) => Json(await appointments.GetVeterinariansAsync(serviceId));
    [HttpGet] public async Task<IActionResult> Slots(int serviceId, int veterinarianId, DateOnly date) => Json(await appointments.GetAvailableSlotsAsync(serviceId, veterinarianId, date));
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id) { var result = await appointments.ChangeStatusAsync(Actor(), id, AppointmentStatus.Cancelled); TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded ? "Randevu iptal edildi." : result.Error; return RedirectToAction(nameof(Details), new { id }); }
    private string UserId() => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new InvalidOperationException();
    private AppointmentActor Actor() => new(UserId(), RoleNames.Member);
}
