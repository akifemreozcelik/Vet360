using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Vet360.Web.Authorization;
using Vet360.Web.Data;
using Vet360.Web.Models.Entities;
using Vet360.Web.Models.Enums;
using Vet360.Web.Models.ViewModels;

namespace Vet360.Web.Controllers;

[Authorize(Roles = RoleNames.Admin)]
public class AdminController(ApplicationDbContext database) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var model = new AdminDashboardViewModel
        {
            TotalServices = await database.Services.AsNoTracking().CountAsync(),
            ActiveServices = await database.Services.AsNoTracking().CountAsync(service => service.IsActive),
            TotalVeterinarians = await database.Veterinarians.AsNoTracking().CountAsync(),
            TotalPets = await database.Pets.AsNoTracking().CountAsync(),
            TotalAppointments = await database.Appointments.AsNoTracking().CountAsync(),
            PendingAppointments = await database.Appointments.AsNoTracking()
                .CountAsync(appointment => appointment.Status == AppointmentStatus.Pending)
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Clinic()
    {
        var clinic = await database.Clinics.AsNoTracking().FirstOrDefaultAsync();
        var model = clinic is null
            ? new ClinicViewModel()
            : new ClinicViewModel
            {
                Id = clinic.Id,
                Name = clinic.Name,
                Address = clinic.Address,
                Phone = clinic.Phone,
                Email = clinic.Email
            };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Clinic(ClinicViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        await using var transaction = await database.Database.BeginTransactionAsync();
        await database.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock({3606001})");

        var clinic = await database.Clinics.FirstOrDefaultAsync();
        if (clinic is null)
        {
            if (model.Id != 0)
            {
                await transaction.RollbackAsync();
                return NotFound();
            }

            clinic = new Clinic();
            database.Clinics.Add(clinic);
        }
        else if (model.Id != clinic.Id)
        {
            await transaction.RollbackAsync();
            return BadRequest("Manipüle edilmiş klinik kimliği kabul edilmedi.");
        }

        clinic.Name = model.Name.Trim();
        clinic.Address = model.Address.Trim();
        clinic.Phone = NormalizeOptional(model.Phone);
        clinic.Email = NormalizeOptional(model.Email)?.ToLowerInvariant();

        await database.SaveChangesAsync();
        await transaction.CommitAsync();

        TempData["Success"] = clinic.Id == model.Id && model.Id != 0
            ? "Klinik bilgileri güncellendi."
            : "Klinik oluşturuldu.";
        return RedirectToAction(nameof(Clinic));
    }

    [HttpGet]
    public async Task<IActionResult> WorkingHours()
    {
        var clinic = await database.Clinics.AsNoTracking().FirstOrDefaultAsync();
        if (clinic is null)
        {
            TempData["Error"] = "Çalışma saatlerini yönetmeden önce klinik bilgisini oluşturun.";
            return RedirectToAction(nameof(Clinic));
        }

        var stored = await database.ClinicWorkingHours.AsNoTracking()
            .Where(hours => hours.ClinicId == clinic.Id)
            .ToListAsync();

        var orderedDays = new[]
        {
            DayOfWeek.Monday,
            DayOfWeek.Tuesday,
            DayOfWeek.Wednesday,
            DayOfWeek.Thursday,
            DayOfWeek.Friday,
            DayOfWeek.Saturday,
            DayOfWeek.Sunday
        };
        var model = new ClinicWorkingHoursViewModel
        {
            ClinicId = clinic.Id,
            ClinicName = clinic.Name,
            Days = orderedDays.Select(day =>
            {
                var hours = stored.SingleOrDefault(value => value.DayOfWeek == day);
                return new ClinicWorkingHourViewModel
                {
                    Id = hours?.Id ?? 0,
                    DayOfWeek = day,
                    DayName = GetTurkishDayName(day),
                    StartTime = hours?.IsClosed == true ? null : hours?.StartTime,
                    EndTime = hours?.IsClosed == true ? null : hours?.EndTime,
                    IsClosed = hours?.IsClosed ?? false
                };
            }).ToList()
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> WorkingHours(ClinicWorkingHoursViewModel model)
    {
        var clinic = await database.Clinics.AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == model.ClinicId);
        if (clinic is null)
        {
            return NotFound();
        }

        if (model.Days is null || model.Days.Count != 7)
        {
            ModelState.AddModelError(string.Empty, "Haftanın yedi günü eksiksiz gönderilmelidir.");
        }
        else
        {
            var groups = model.Days.GroupBy(day => day.DayOfWeek).ToList();
            if (groups.Any(group => group.Count() != 1))
            {
                ModelState.AddModelError(string.Empty, "Hafta günleri tekrar edemez.");
            }

            foreach (var day in model.Days ?? new List<ClinicWorkingHourViewModel>())
            {
                if (!Enum.IsDefined(day.DayOfWeek))
                {
                    ModelState.AddModelError(string.Empty, "Geçersiz hafta günü bulundu.");
                    continue;
                }

                if (!day.IsClosed && (!day.StartTime.HasValue || !day.EndTime.HasValue))
                {
                    ModelState.AddModelError(
                        string.Empty,
                        $"{GetTurkishDayName(day.DayOfWeek)} günü için açılış ve kapanış saatleri zorunludur.");
                }
                else if (!day.IsClosed
                    && day.StartTime.HasValue
                    && day.EndTime.HasValue
                    && day.EndTime.Value <= day.StartTime.Value)
                {
                    ModelState.AddModelError(
                        string.Empty,
                        $"{GetTurkishDayName(day.DayOfWeek)} günü kapanış saati açılış saatinden sonra olmalıdır.");
                }
            }
        }

        if (!ModelState.IsValid)
        {
            model.ClinicName = clinic.Name;
            return View(model);
        }

        await using var transaction = await database.Database.BeginTransactionAsync();
        await PostgreSqlAdvisoryLocks.AcquireAdminManagementAsync(database);
        clinic = await database.Clinics.AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == model.ClinicId);
        if (clinic is null)
        {
            await transaction.RollbackAsync();
            return NotFound();
        }

        try
        {
            var scheduledHours = model.Days!.ToDictionary(day => day.DayOfWeek);
            var existingAvailabilities = await database.VeterinarianAvailabilities.AsNoTracking()
                .Where(availability => availability.Veterinarian.ClinicId == clinic.Id)
                .Select(availability => new
                {
                    availability.DayOfWeek,
                    availability.StartTime,
                    availability.EndTime
                })
                .ToListAsync();
            var invalidAvailability = existingAvailabilities.FirstOrDefault(availability =>
                !scheduledHours.TryGetValue(availability.DayOfWeek, out var hours)
                || hours.IsClosed
                || availability.StartTime < hours.StartTime.GetValueOrDefault()
                || availability.EndTime > hours.EndTime.GetValueOrDefault());
            if (invalidAvailability is not null)
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError(
                    string.Empty,
                    "Klinik saatleri, mevcut veteriner müsaitliklerini kapsamalıdır. Önce müsaitlikleri güncelleyin.");
                model.ClinicName = clinic.Name;
                return View(model);
            }

            var existing = await database.ClinicWorkingHours
                .Where(hours => hours.ClinicId == clinic.Id)
                .ToListAsync();

            foreach (var day in model.Days ?? new List<ClinicWorkingHourViewModel>())
            {
                var record = existing.SingleOrDefault(value => value.DayOfWeek == day.DayOfWeek);
                if (record is null)
                {
                    record = new ClinicWorkingHour
                    {
                        ClinicId = clinic.Id,
                        DayOfWeek = day.DayOfWeek
                    };
                    database.ClinicWorkingHours.Add(record);
                }

                record.IsClosed = day.IsClosed;
                record.StartTime = day.IsClosed ? TimeOnly.MinValue : day.StartTime.GetValueOrDefault();
                record.EndTime = day.IsClosed ? TimeOnly.MinValue : day.EndTime.GetValueOrDefault();
            }

            await database.SaveChangesAsync();
            await transaction.CommitAsync();
            TempData["Success"] = "Haftalık çalışma saatleri kaydedildi.";
            return RedirectToAction(nameof(WorkingHours));
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "Çalışma saatleri kaydedilemedi. Saatleri ve tekrar eden günleri kontrol edin.";
            model.ClinicName = clinic.Name;
            return View(model);
        }
    }

    private static string? NormalizeOptional(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string GetTurkishDayName(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "Pazartesi",
        DayOfWeek.Tuesday => "Salı",
        DayOfWeek.Wednesday => "Çarşamba",
        DayOfWeek.Thursday => "Perşembe",
        DayOfWeek.Friday => "Cuma",
        DayOfWeek.Saturday => "Cumartesi",
        DayOfWeek.Sunday => "Pazar",
        _ => day.ToString()
    };
}
