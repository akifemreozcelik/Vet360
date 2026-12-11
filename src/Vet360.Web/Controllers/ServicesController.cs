using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Vet360.Web.Authorization;
using Vet360.Web.Data;
using Vet360.Web.Models.Entities;
using Vet360.Web.Models.ViewModels;

namespace Vet360.Web.Controllers;

[Authorize(Roles = RoleNames.Admin)]
public class ServicesController(
    ApplicationDbContext database,
    ILogger<ServicesController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? search, bool? active, string? sort)
    {
        var query = database.Services.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(service => EF.Functions.ILike(service.Name, $"%{term}%"));
        }

        if (active.HasValue)
        {
            query = query.Where(service => service.IsActive == active.Value);
        }

        query = sort switch
        {
            "name-desc" => query.OrderByDescending(service => service.Name),
            "price" => query.OrderBy(service => service.Price),
            "price-desc" => query.OrderByDescending(service => service.Price),
            "duration" => query.OrderBy(service => service.DurationMinutes),
            _ => query.OrderBy(service => service.Name)
        };

        ViewBag.Search = search;
        ViewBag.Active = active;
        ViewBag.Sort = sort;
        return View(await query.ToListAsync());
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var service = await database.Services.AsNoTracking()
            .Include(candidate => candidate.Clinic)
            .FirstOrDefaultAsync(candidate => candidate.Id == id);
        return service is null ? NotFound() : View(service);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var clinic = await database.Clinics.AsNoTracking().FirstOrDefaultAsync();
        if (clinic is null)
        {
            TempData["Error"] = "Önce klinik bilgilerini oluşturun.";
            return RedirectToAction(nameof(AdminController.Clinic), "Admin");
        }

        return View(new ServiceViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ServiceViewModel model)
    {
        return await SaveCreateAsync(model);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var service = await database.Services.AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == id);
        if (service is null)
        {
            return NotFound();
        }

        return View(new ServiceViewModel
        {
            Id = service.Id,
            Name = service.Name,
            Description = service.Description,
            DurationMinutes = service.DurationMinutes,
            Price = service.Price.ToString("0.00", CultureInfo.GetCultureInfo("tr-TR")),
            IsActive = service.IsActive
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ServiceViewModel model)
    {
        if (id != model.Id)
        {
            return BadRequest("Manipüle edilmiş hizmet kimliği kabul edilmedi.");
        }

        if (!await database.Services.AsNoTracking().AnyAsync(candidate => candidate.Id == id))
        {
            return NotFound();
        }

        if (!TryParseTurkishPrice(model.Price, out var price))
        {
            ModelState.AddModelError(nameof(model.Price), "Ücreti örnekteki gibi ondalık ayırıcıyla girin: 1250,50");
        }
        else if (price < 0 || price > 99999999.99m)
        {
            ModelState.AddModelError(nameof(model.Price), "Hizmet ücreti 0 ile 99.999.999,99 arasında olmalıdır.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        await using var transaction = await database.Database.BeginTransactionAsync();
        await PostgreSqlAdvisoryLocks.AcquireAdminManagementAsync(database);
        var service = await database.Services
            .FirstOrDefaultAsync(candidate => candidate.Id == id);
        if (service is null)
        {
            await transaction.RollbackAsync();
            return NotFound();
        }

        service.Name = model.Name.Trim();
        service.Description = NormalizeOptional(model.Description);
        service.DurationMinutes = model.DurationMinutes;
        service.Price = price;
        service.IsActive = model.IsActive;

        try
        {
            await database.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync();
            logger.LogError(exception, "Service update failed for {ServiceId}.", id);
            ModelState.AddModelError(string.Empty, "Hizmet güncellenemedi. Girilen bilgileri kontrol edin.");
            return View(model);
        }

        TempData["Success"] = "Hizmet güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        var service = await database.Services.AsNoTracking()
            .Include(candidate => candidate.Appointments)
            .FirstOrDefaultAsync(candidate => candidate.Id == id);
        if (service is null)
        {
            return NotFound();
        }

        ViewBag.HasAppointments = service.Appointments.Count > 0;
        return View(service);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        await using var transaction = await database.Database.BeginTransactionAsync();
        await PostgreSqlAdvisoryLocks.AcquireAdminManagementAsync(database);
        var service = await database.Services
            .Include(candidate => candidate.Appointments)
            .Include(candidate => candidate.VeterinarianServices)
            .FirstOrDefaultAsync(candidate => candidate.Id == id);
        if (service is null)
        {
            await transaction.RollbackAsync();
            return NotFound();
        }

        if (service.Appointments.Count > 0)
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "Randevu geçmişi olan hizmet silinemez. Hizmeti pasife alabilirsiniz.";
            return RedirectToAction(nameof(Delete), new { id });
        }

        try
        {
            database.Services.Remove(service);
            await database.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync();
            logger.LogWarning(exception, "Service deletion failed for {ServiceId}.", id);
            TempData["Error"] = "Hizmet silinemedi. İlişkili kayıtları kontrol edin.";
            return RedirectToAction(nameof(Delete), new { id });
        }

        TempData["Success"] = "Hizmet silindi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Deactivate(int id)
    {
        await using var transaction = await database.Database.BeginTransactionAsync();
        await PostgreSqlAdvisoryLocks.AcquireAdminManagementAsync(database);
        var service = await database.Services.FirstOrDefaultAsync(candidate => candidate.Id == id);
        if (service is null)
        {
            await transaction.RollbackAsync();
            return NotFound();
        }

        service.IsActive = false;
        try
        {
            await database.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync();
            logger.LogError(exception, "Service deactivation failed for {ServiceId}.", id);
            TempData["Error"] = "Hizmet pasife alınamadı.";
            return RedirectToAction(nameof(Index));
        }

        TempData["Success"] = "Hizmet pasife alındı.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> SaveCreateAsync(ServiceViewModel model)
    {
        var clinic = await database.Clinics.AsNoTracking().FirstOrDefaultAsync();
        if (clinic is null)
        {
            TempData["Error"] = "Önce klinik bilgilerini oluşturun.";
            return RedirectToAction(nameof(AdminController.Clinic), "Admin");
        }

        if (!TryParseTurkishPrice(model.Price, out var price))
        {
            ModelState.AddModelError(nameof(model.Price), "Ücreti örnekteki gibi ondalık ayırıcıyla girin: 1250,50");
        }
        else if (price < 0 || price > 99999999.99m)
        {
            ModelState.AddModelError(nameof(model.Price), "Hizmet ücreti 0 ile 99.999.999,99 arasında olmalıdır.");
        }

        if (!ModelState.IsValid)
        {
            return View("Create", model);
        }

        await using var transaction = await database.Database.BeginTransactionAsync();
        await PostgreSqlAdvisoryLocks.AcquireAdminManagementAsync(database);
        clinic = await database.Clinics.AsNoTracking()
            .OrderBy(candidate => candidate.Id)
            .FirstOrDefaultAsync();
        if (clinic is null)
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "Önce klinik bilgilerini oluşturun.";
            return RedirectToAction(nameof(AdminController.Clinic), "Admin");
        }

        var service = new Service
        {
            ClinicId = clinic.Id,
            Name = model.Name.Trim(),
            Description = NormalizeOptional(model.Description),
            DurationMinutes = model.DurationMinutes,
            Price = price,
            IsActive = model.IsActive
        };

        database.Services.Add(service);
        try
        {
            await database.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync();
            logger.LogError(exception, "Service creation failed.");
            ModelState.AddModelError(string.Empty, "Hizmet oluşturulamadı. Girilen bilgileri kontrol edin.");
            return View("Create", model);
        }

        TempData["Success"] = "Hizmet oluşturuldu.";
        return RedirectToAction(nameof(Index));
    }

    private static bool TryParseTurkishPrice(string? text, out decimal price)
    {
        price = 0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var turkish = CultureInfo.GetCultureInfo("tr-TR");
        var normalized = text.Trim();
        if (normalized.Contains(','))
        {
            return decimal.TryParse(
                normalized,
                NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands,
                turkish,
                out price);
        }

        if (normalized.Contains('.'))
        {
            return decimal.TryParse(
                normalized,
                NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out price);
        }

        return decimal.TryParse(
            normalized,
            NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands,
            turkish,
            out price)
            || decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out price);
    }

    private static string? NormalizeOptional(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
