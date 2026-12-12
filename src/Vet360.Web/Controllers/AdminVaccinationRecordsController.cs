using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Vet360.Web.Authorization;
using Vet360.Web.Data;
using Vet360.Web.Models.Entities;
using Vet360.Web.Models.ViewModels;
using Vet360.Web.Services;

namespace Vet360.Web.Controllers;

[Authorize(Roles = RoleNames.Admin)]
public class AdminVaccinationRecordsController(
    ApplicationDbContext database,
    ILogger<AdminVaccinationRecordsController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? search, int? petId)
    {
        var query = database.VaccinationRecords.AsNoTracking()
            .Include(record => record.Pet)
                .ThenInclude(pet => pet.Owner)
            .Include(record => record.Veterinarian)
                .ThenInclude(veterinarian => veterinarian.ApplicationUser)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(record =>
                EF.Functions.ILike(record.Pet.Name, $"%{term}%")
                || EF.Functions.ILike(record.VaccineName, $"%{term}%")
                || EF.Functions.ILike(record.Pet.Owner.FirstName + " " + record.Pet.Owner.LastName, $"%{term}%"));
        }

        if (petId.HasValue)
        {
            query = query.Where(record => record.PetId == petId.Value);
        }

        ViewBag.Search = search;
        ViewBag.PetId = petId;
        return View(await query
            .OrderByDescending(record => record.VaccinationDate)
            .ThenBy(record => record.Pet.Name)
            .ToListAsync());
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var record = await GetRecordQuery()
            .FirstOrDefaultAsync(candidate => candidate.Id == id);
        return record is null ? NotFound() : View(record);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var model = new VaccinationFormViewModel();
        await PopulateSelectionsAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        VaccinationFormViewModel model,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            await PopulateSelectionsAsync(model);
            return View(model);
        }

        var pet = await database.Pets.AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == model.PetId, cancellationToken);
        var veterinarianExists = await database.Veterinarians.AsNoTracking()
            .AnyAsync(candidate => candidate.Id == model.VeterinarianId, cancellationToken);
        if (pet is null)
        {
            ModelState.AddModelError(nameof(model.PetId), "Geçerli bir evcil hayvan seçin.");
        }
        else if (model.VaccinationDate.HasValue && model.VaccinationDate.Value < pet.BirthDate)
        {
            ModelState.AddModelError(
                nameof(model.VaccinationDate),
                "Aşı tarihi hayvanın doğum tarihinden önce olamaz.");
        }

        if (!veterinarianExists)
        {
            ModelState.AddModelError(nameof(model.VeterinarianId), "Geçerli bir veteriner seçin.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateSelectionsAsync(model);
            return View(model);
        }

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await PostgreSqlAdvisoryLocks.AcquireAdminManagementAsync(database, cancellationToken);
        if (await DuplicateExistsAsync(model.PetId, model.VaccineName, model.VaccinationDate!.Value, null))
        {
            await transaction.RollbackAsync(cancellationToken);
            ModelState.AddModelError(
                nameof(model.VaccineName),
                "Aynı hayvan için aynı gün aynı aşı adına sahip kayıt zaten var.");
            await PopulateSelectionsAsync(model);
            return View(model);
        }

        var record = new VaccinationRecord
        {
            PetId = model.PetId,
            VeterinarianId = model.VeterinarianId,
            VaccineName = model.VaccineName.Trim(),
            VaccinationDate = model.VaccinationDate!.Value,
            NextDoseDate = model.NextDoseDate,
            Notes = NormalizeOptional(model.Notes)
        };
        database.VaccinationRecords.Add(record);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync(cancellationToken);
            logger.LogError(exception, "Vaccination record creation failed for pet {PetId}.", model.PetId);
            ModelState.AddModelError(string.Empty, "Aşı kaydı oluşturulamadı. Bilgileri kontrol edin.");
            await PopulateSelectionsAsync(model);
            return View(model);
        }

        TempData["Success"] = "Aşı kaydı oluşturuldu.";
        return RedirectToAction(nameof(Details), new { id = record.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var record = await database.VaccinationRecords.AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == id);
        if (record is null)
        {
            return NotFound();
        }

        var model = ToForm(record);
        await PopulateSelectionsAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        VaccinationFormViewModel model,
        CancellationToken cancellationToken)
    {
        if (id != model.Id)
        {
            return BadRequest("Manipüle edilmiş aşı kaydı kimliği kabul edilmedi.");
        }

        var record = await database.VaccinationRecords
            .FirstOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (record is null)
        {
            return NotFound();
        }

        if (record.PetId != model.PetId)
        {
            ModelState.AddModelError(nameof(model.PetId), "Aşı kaydının hayvan bağlantısı değiştirilemez.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateSelectionsAsync(model);
            return View(model);
        }

        var pet = await database.Pets.AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == record.PetId, cancellationToken);
        var veterinarianExists = await database.Veterinarians.AsNoTracking()
            .AnyAsync(candidate => candidate.Id == model.VeterinarianId, cancellationToken);
        if (pet is null)
        {
            return NotFound();
        }

        if (model.VaccinationDate.HasValue && model.VaccinationDate.Value < pet.BirthDate)
        {
            ModelState.AddModelError(
                nameof(model.VaccinationDate),
                "Aşı tarihi hayvanın doğum tarihinden önce olamaz.");
        }

        if (!veterinarianExists)
        {
            ModelState.AddModelError(nameof(model.VeterinarianId), "Geçerli bir veteriner seçin.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateSelectionsAsync(model);
            return View(model);
        }

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await PostgreSqlAdvisoryLocks.AcquireAdminManagementAsync(database, cancellationToken);
        if (await DuplicateExistsAsync(
            record.PetId,
            model.VaccineName,
            model.VaccinationDate!.Value,
            record.Id))
        {
            await transaction.RollbackAsync(cancellationToken);
            ModelState.AddModelError(
                nameof(model.VaccineName),
                "Aynı hayvan için aynı gün aynı aşı adına sahip kayıt zaten var.");
            await PopulateSelectionsAsync(model);
            return View(model);
        }

        record.VeterinarianId = model.VeterinarianId;
        record.VaccineName = model.VaccineName.Trim();
        record.VaccinationDate = model.VaccinationDate!.Value;
        record.NextDoseDate = model.NextDoseDate;
        record.Notes = NormalizeOptional(model.Notes);

        try
        {
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync(cancellationToken);
            logger.LogError(exception, "Vaccination record update failed for record {RecordId}.", id);
            ModelState.AddModelError(string.Empty, "Aşı kaydı güncellenemedi. Bilgileri kontrol edin.");
            await PopulateSelectionsAsync(model);
            return View(model);
        }

        TempData["Success"] = "Aşı kaydı güncellendi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        var record = await GetRecordQuery()
            .FirstOrDefaultAsync(candidate => candidate.Id == id);
        return record is null ? NotFound() : View(record);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
    {
        var record = await database.VaccinationRecords
            .FirstOrDefaultAsync(candidate => candidate.Id == id, cancellationToken);
        if (record is null)
        {
            return NotFound();
        }

        database.VaccinationRecords.Remove(record);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            logger.LogWarning(exception, "Vaccination deletion failed for record {RecordId}.", id);
            TempData["Error"] = "Aşı kaydı silinemedi. İlişkili kayıtları kontrol edin.";
            return RedirectToAction(nameof(Delete), new { id });
        }

        TempData["Success"] = "Aşı kaydı silindi.";
        return RedirectToAction(nameof(Index));
    }

    private IQueryable<VaccinationRecord> GetRecordQuery()
        => database.VaccinationRecords.AsNoTracking()
            .Include(record => record.Pet)
                .ThenInclude(pet => pet.Owner)
            .Include(record => record.Veterinarian)
                .ThenInclude(veterinarian => veterinarian.ApplicationUser);

    private async Task PopulateSelectionsAsync(VaccinationFormViewModel model)
    {
        model.Pets = await database.Pets.AsNoTracking()
            .OrderBy(pet => pet.Name)
            .Select(pet => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem(
                $"{pet.Name} ({pet.Owner.FirstName} {pet.Owner.LastName})",
                pet.Id.ToString(),
                pet.Id == model.PetId))
            .ToListAsync();

        model.Veterinarians = await database.Veterinarians.AsNoTracking()
            .OrderBy(veterinarian => veterinarian.ApplicationUser.FirstName)
            .ThenBy(veterinarian => veterinarian.ApplicationUser.LastName)
            .Select(veterinarian => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem(
                $"{veterinarian.ApplicationUser.FirstName} {veterinarian.ApplicationUser.LastName}",
                veterinarian.Id.ToString(),
                veterinarian.Id == model.VeterinarianId))
            .ToListAsync();
    }

    private async Task<bool> DuplicateExistsAsync(
        int petId,
        string vaccineName,
        DateOnly vaccinationDate,
        int? excludedId)
    {
        var names = await database.VaccinationRecords.AsNoTracking()
            .Where(record => record.PetId == petId
                && record.VaccinationDate == vaccinationDate
                && (!excludedId.HasValue || record.Id != excludedId.Value))
            .Select(record => record.VaccineName)
            .ToListAsync();

        return names.Any(name => string.Equals(
            name.Trim(),
            vaccineName.Trim(),
            StringComparison.OrdinalIgnoreCase));
    }

    private static VaccinationFormViewModel ToForm(VaccinationRecord record) => new()
    {
        Id = record.Id,
        PetId = record.PetId,
        VeterinarianId = record.VeterinarianId,
        VaccineName = record.VaccineName,
        VaccinationDate = record.VaccinationDate,
        NextDoseDate = record.NextDoseDate,
        Notes = record.Notes
    };

    private static string? NormalizeOptional(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
