using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Vet360.Web.Authorization;
using Vet360.Web.DTOs;
using Vet360.Web.Models.Enums;
using Vet360.Web.Services;

namespace Vet360.Web.Controllers.Api;

[ApiController, Route("api/appointments"), Authorize(Roles = RoleNames.Admin + "," + RoleNames.Veterinarian + "," + RoleNames.Member)]
public sealed class AppointmentsApiController(IAppointmentService appointments) : ControllerBase
{
    private static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");

    [HttpGet("availability")]
    public async Task<ActionResult<IReadOnlyList<AvailableSlotDto>>> Availability(
        int veterinarianId, int serviceId, DateOnly date, CancellationToken cancellationToken)
    {
        if (veterinarianId <= 0 || serviceId <= 0 || date == default)
            return ValidationProblem("Veteriner, hizmet ve tarih zorunludur.");
        var slots = await appointments.GetAvailableSlotsAsync(serviceId, veterinarianId, date, null, cancellationToken);
        return Ok(slots.Select(x => new AvailableSlotDto(x.Value, x.Label)));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AppointmentDto>>> Get(
        DateOnly? startDate, DateOnly? endDate, AppointmentStatus? status,
        int? veterinarianId, int? serviceId, int page = 1, int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 || veterinarianId <= 0 || serviceId <= 0
            || startDate.HasValue && endDate.HasValue && startDate > endDate)
            return ValidationProblem("Filtre veya sayfalama değerleri geçersiz.");
        var items = await appointments.ListAsync(Actor(), new(startDate, veterinarianId, serviceId, status, endDate), cancellationToken);
        return Ok(items.Skip((page - 1) * pageSize).Take(pageSize).Select(ToDto));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<AppointmentDetailDto>> GetById(int id, CancellationToken cancellationToken)
    {
        if (id <= 0) return NotFound();
        var item = await appointments.GetAsync(Actor(), id, cancellationToken);
        return item is null ? NotFound() : Ok(new AppointmentDetailDto(item.Id, item.PetName, item.ServiceName,
            item.VeterinarianName, item.StartUtc, item.EndUtc, item.DurationMinutes, item.Price, item.Status, item.ExaminationNotes));
    }

    [HttpPost, Authorize(Roles = RoleNames.Member), ValidateAntiForgeryToken]
    public async Task<ActionResult<AppointmentDetailDto>> Create(
        CreateAppointmentRequest request, CancellationToken cancellationToken)
    {
        if (!request.StartDateTime.HasValue) return ValidationProblem(ModelState);
        var local = TimeZoneInfo.ConvertTime(request.StartDateTime.Value, Istanbul);
        var result = await appointments.CreateAsync(UserId(), request.PetId, request.ServiceId,
            request.VeterinarianId, DateOnly.FromDateTime(local.DateTime), TimeOnly.FromDateTime(local.DateTime), cancellationToken);
        if (!result.Succeeded)
        {
            if (result.Error?.Contains("uygun", StringComparison.OrdinalIgnoreCase) == true
                || result.Error?.Contains("çakış", StringComparison.OrdinalIgnoreCase) == true)
                return Conflict(new ProblemDetails { Status = StatusCodes.Status409Conflict, Title = "Randevu oluşturulamadı", Detail = result.Error });
            if (result.Error?.Contains("hayvan", StringComparison.OrdinalIgnoreCase) == true) return NotFound();
            return BadRequest(new ProblemDetails { Status = StatusCodes.Status400BadRequest, Title = "Geçersiz randevu talebi", Detail = result.Error });
        }
        var created = await appointments.GetAsync(Actor(), result.AppointmentId!.Value, cancellationToken);
        var dto = new AppointmentDetailDto(created!.Id, created.PetName, created.ServiceName, created.VeterinarianName,
            created.StartUtc, created.EndUtc, created.DurationMinutes, created.Price, created.Status, created.ExaminationNotes);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, dto);
    }

    private string UserId() => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new InvalidOperationException();
    private AppointmentActor Actor() => new(UserId(), User.IsInRole(RoleNames.Admin) ? RoleNames.Admin
        : User.IsInRole(RoleNames.Veterinarian) ? RoleNames.Veterinarian : RoleNames.Member);
    private static AppointmentDto ToDto(AppointmentItem x) => new(x.Id, x.PetName, x.ServiceName,
        x.VeterinarianName, x.StartUtc, x.EndUtc, x.DurationMinutes, x.Price, x.Status);
}
