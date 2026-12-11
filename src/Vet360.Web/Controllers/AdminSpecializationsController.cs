using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Vet360.Web.Authorization;
using Vet360.Web.Data;
using Vet360.Web.Models.Entities;
using Vet360.Web.Models.ViewModels;

namespace Vet360.Web.Controllers;

[Authorize(Roles = RoleNames.Admin)]
public class AdminSpecializationsController(
    ApplicationDbContext database,
    ILogger<AdminSpecializationsController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var specializations = await database.Specializations.AsNoTracking()
            .OrderBy(specialization => specialization.Name)
            .Select(specialization => new SpecializationListItemViewModel
            {
                Id = specialization.Id,
                Name = specialization.Name,
                Description = specialization.Description,
                VeterinarianCount = specialization.VeterinarianSpecializations.Count
            })
            .ToListAsync();

        return View(specializations);
    }

    [HttpGet]
    public IActionResult Create() => View(new SpecializationFormViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(SpecializationFormViewModel model)
    {
        var name = NormalizeName(model.Name);
        if (name.Length == 0)
        {
            ModelState.AddModelError(nameof(model.Name), "Uzmanlık alanı adı zorunludur.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        await using var transaction = await database.Database.BeginTransactionAsync();
        await PostgreSqlAdvisoryLocks.AcquireAdminManagementAsync(database);
        if (await HasDuplicateNameAsync(name))
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(nameof(model.Name), "Bu uzmanlık alanı zaten kayıtlı.");
            return View(model);
        }

        database.Specializations.Add(new Specialization
        {
            Name = name,
            Description = NormalizeOptional(model.Description)
        });

        try
        {
            await database.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync();
            logger.LogError(exception, "Specialization creation failed.");
            ModelState.AddModelError(string.Empty, "Uzmanlık alanı kaydedilemedi.");
            return View(model);
        }

        TempData["Success"] = "Uzmanlık alanı eklendi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var specialization = await database.Specializations.AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == id);
        if (specialization is null)
        {
            return NotFound();
        }

        return View(new SpecializationFormViewModel
        {
            Id = specialization.Id,
            Name = specialization.Name,
            Description = specialization.Description
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, SpecializationFormViewModel model)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        var name = NormalizeName(model.Name);
        if (name.Length == 0)
        {
            ModelState.AddModelError(nameof(model.Name), "Uzmanlık alanı adı zorunludur.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        await using var transaction = await database.Database.BeginTransactionAsync();
        await PostgreSqlAdvisoryLocks.AcquireAdminManagementAsync(database);
        var specialization = await database.Specializations
            .FirstOrDefaultAsync(candidate => candidate.Id == id);
        if (specialization is null)
        {
            await transaction.RollbackAsync();
            return NotFound();
        }

        if (await HasDuplicateNameAsync(name, id))
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(nameof(model.Name), "Bu uzmanlık alanı zaten kayıtlı.");
            return View(model);
        }

        specialization.Name = name;
        specialization.Description = NormalizeOptional(model.Description);
        try
        {
            await database.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync();
            logger.LogError(exception, "Specialization update failed for {SpecializationId}.", id);
            ModelState.AddModelError(string.Empty, "Uzmanlık alanı güncellenemedi.");
            return View(model);
        }

        TempData["Success"] = "Uzmanlık alanı güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        var specialization = await database.Specializations.AsNoTracking()
            .Include(candidate => candidate.VeterinarianSpecializations)
            .FirstOrDefaultAsync(candidate => candidate.Id == id);
        return specialization is null ? NotFound() : View(specialization);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        await using var transaction = await database.Database.BeginTransactionAsync();
        await PostgreSqlAdvisoryLocks.AcquireAdminManagementAsync(database);
        var specialization = await database.Specializations
            .Include(candidate => candidate.VeterinarianSpecializations)
            .FirstOrDefaultAsync(candidate => candidate.Id == id);
        if (specialization is null)
        {
            await transaction.RollbackAsync();
            return NotFound();
        }

        if (specialization.VeterinarianSpecializations.Count > 0)
        {
            await transaction.RollbackAsync();
            TempData["Error"] = "Veterinerlerle ilişkili uzmanlık alanı silinemez.";
            return RedirectToAction(nameof(Delete), new { id });
        }

        database.Specializations.Remove(specialization);
        try
        {
            await database.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync();
            logger.LogError(exception, "Specialization deletion failed for {SpecializationId}.", id);
            TempData["Error"] = "Uzmanlık alanı silinemedi. İlişkili kayıtları kontrol edin.";
            return RedirectToAction(nameof(Delete), new { id });
        }

        TempData["Success"] = "Uzmanlık alanı silindi.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<bool> HasDuplicateNameAsync(string name, int? exceptId = null)
    {
        var names = await database.Specializations.AsNoTracking()
            .Where(specialization => !exceptId.HasValue || specialization.Id != exceptId.Value)
            .Select(specialization => specialization.Name)
            .ToListAsync();

        return names.Any(existing =>
            string.Equals(NormalizeName(existing), name, StringComparison.OrdinalIgnoreCase));
    }

    private static string NormalizeName(string? name)
        => string.Join(' ', (name ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string? NormalizeOptional(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
