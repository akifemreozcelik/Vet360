using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Vet360.Web.Authorization;
using Vet360.Web.Data;
using Vet360.Web.Models.Entities;
using Vet360.Web.Models.ViewModels;
using Vet360.Web.Services;

namespace Vet360.Web.Controllers;

[Authorize(Roles = RoleNames.Member)]
public class PetsController(
    ApplicationDbContext database,
    PetPhotoStorage photos,
    ILogger<PetsController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? search, string? species)
    {
        var ownerId = CurrentOwnerId();
        if (ownerId is null)
        {
            return Challenge();
        }

        var query = database.Pets.AsNoTracking().Where(pet => pet.OwnerId == ownerId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(pet => EF.Functions.ILike(pet.Name, $"%{term}%"));
        }

        if (!string.IsNullOrWhiteSpace(species))
        {
            var type = species.Trim();
            query = query.Where(pet => EF.Functions.ILike(pet.Species, type));
        }

        var today = IstanbulDate.Today;
        var pets = await query.OrderBy(pet => pet.Name)
            .Select(pet => new PetListItemViewModel
            {
                Id = pet.Id,
                Name = pet.Name,
                Species = pet.Species,
                Breed = pet.Breed,
                BirthDate = pet.BirthDate!.Value,
                Weight = pet.Weight!.Value,
                PhotoFileName = pet.PhotoFileName
            })
            .ToListAsync();

        foreach (var pet in pets)
        {
            pet.Age = PetAgeFormatter.Format(pet.BirthDate, today);
        }

        ViewBag.Search = search;
        ViewBag.Species = species;
        return View(pets);
    }

    [HttpGet]
    public IActionResult Create() => View(new PetFormViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(6_000_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 6_000_000)]
    public async Task<IActionResult> Create(PetFormViewModel model, CancellationToken cancellationToken)
    {
        var ownerId = CurrentOwnerId();
        if (ownerId is null)
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var pet = new Pet
        {
            OwnerId = ownerId,
            Name = model.Name.Trim(),
            Species = model.Species.Trim(),
            Breed = model.Breed.Trim(),
            BirthDate = model.BirthDate,
            Weight = model.Weight
        };

        string? newPhoto = null;
        if (model.Photo is not null)
        {
            try
            {
                newPhoto = await photos.SaveAsync(model.Photo, cancellationToken);
            }
            catch (InvalidPetPhotoException exception)
            {
                ModelState.AddModelError(nameof(model.Photo), exception.Message);
                return View(model);
            }
            catch (IOException exception)
            {
                logger.LogError(exception, "Pet photo storage failed during creation.");
                ModelState.AddModelError(nameof(model.Photo), "Fotoğraf güvenli biçimde kaydedilemedi.");
                return View(model);
            }
            catch (UnauthorizedAccessException exception)
            {
                logger.LogError(exception, "Pet photo storage access was denied during creation.");
                ModelState.AddModelError(nameof(model.Photo), "Fotoğraf güvenli biçimde kaydedilemedi.");
                return View(model);
            }
        }

        pet.PhotoFileName = newPhoto;
        database.Pets.Add(pet);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            logger.LogError(exception, "Pet creation failed for owner {OwnerId}.", ownerId);
            await TryDeletePhotoAsync(newPhoto);
            ModelState.AddModelError(string.Empty, "Evcil hayvan kaydedilemedi. Bilgileri kontrol edip tekrar deneyin.");
            return View(model);
        }

        TempData["Success"] = "Evcil hayvan kaydedildi.";
        return RedirectToAction(nameof(Details), new { id = pet.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var ownerId = CurrentOwnerId();
        if (ownerId is null)
        {
            return Challenge();
        }

        var pet = await database.Pets.AsNoTracking()
            .Where(candidate => candidate.Id == id && candidate.OwnerId == ownerId)
            .Select(candidate => new PetDetailsViewModel
            {
                Id = candidate.Id,
                Name = candidate.Name,
                Species = candidate.Species,
                Breed = candidate.Breed,
                BirthDate = candidate.BirthDate!.Value,
                Weight = candidate.Weight!.Value,
                PhotoFileName = candidate.PhotoFileName,
                OwnerName = "Ben"
            })
            .FirstOrDefaultAsync();
        if (pet is null)
        {
            return NotFound();
        }

        pet.Age = PetAgeFormatter.Format(pet.BirthDate, IstanbulDate.Today);
        pet.Vaccinations = await GetPetVaccinations(pet.Id, ownerId);
        return View(pet);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var ownerId = CurrentOwnerId();
        if (ownerId is null)
        {
            return Challenge();
        }

        var pet = await database.Pets.AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.Id == id && candidate.OwnerId == ownerId);
        if (pet is null)
        {
            return NotFound();
        }

        return View(new PetFormViewModel
        {
            Name = pet.Name,
            Species = pet.Species,
            Breed = pet.Breed,
            BirthDate = pet.BirthDate,
            Weight = pet.Weight
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(6_000_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 6_000_000)]
    public async Task<IActionResult> Edit(int id, PetFormViewModel model, CancellationToken cancellationToken)
    {
        var ownerId = CurrentOwnerId();
        if (ownerId is null)
        {
            return Challenge();
        }

        var pet = await database.Pets
            .FirstOrDefaultAsync(candidate => candidate.Id == id && candidate.OwnerId == ownerId);
        if (pet is null)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        string? newPhoto = null;
        if (model.Photo is not null)
        {
            try
            {
                newPhoto = await photos.SaveAsync(model.Photo, cancellationToken);
            }
            catch (InvalidPetPhotoException exception)
            {
                ModelState.AddModelError(nameof(model.Photo), exception.Message);
                return View(model);
            }
            catch (IOException exception)
            {
                logger.LogError(exception, "Pet photo storage failed during update for pet {PetId}.", id);
                ModelState.AddModelError(nameof(model.Photo), "Fotoğraf güvenli biçimde kaydedilemedi.");
                return View(model);
            }
            catch (UnauthorizedAccessException exception)
            {
                logger.LogError(exception, "Pet photo storage access was denied during update for pet {PetId}.", id);
                ModelState.AddModelError(nameof(model.Photo), "Fotoğraf güvenli biçimde kaydedilemedi.");
                return View(model);
            }
        }

        var oldPhoto = pet.PhotoFileName;
        pet.Name = model.Name.Trim();
        pet.Species = model.Species.Trim();
        pet.Breed = model.Breed.Trim();
        pet.BirthDate = model.BirthDate;
        pet.Weight = model.Weight;
        if (newPhoto is not null)
        {
            pet.PhotoFileName = newPhoto;
        }

        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            logger.LogError(exception, "Pet update failed for pet {PetId}.", id);
            await TryDeletePhotoAsync(newPhoto);
            ModelState.AddModelError(string.Empty, "Evcil hayvan güncellenemedi. Bilgileri kontrol edip tekrar deneyin.");
            return View(model);
        }

        if (newPhoto is not null && oldPhoto is not null)
        {
            await TryDeletePhotoAsync(oldPhoto);
        }

        TempData["Success"] = "Evcil hayvan bilgileri güncellendi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        var ownerId = CurrentOwnerId();
        if (ownerId is null)
        {
            return Challenge();
        }

        var pet = await database.Pets.AsNoTracking()
            .Where(candidate => candidate.Id == id && candidate.OwnerId == ownerId)
            .Select(candidate => new PetListItemViewModel
            {
                Id = candidate.Id,
                Name = candidate.Name,
                Species = candidate.Species,
                Breed = candidate.Breed,
                BirthDate = candidate.BirthDate!.Value,
                Weight = candidate.Weight!.Value,
                PhotoFileName = candidate.PhotoFileName
            })
            .FirstOrDefaultAsync();
        if (pet is null)
        {
            return NotFound();
        }

        pet.Age = PetAgeFormatter.Format(pet.BirthDate, IstanbulDate.Today);
        ViewBag.HasHistory = await HasHealthHistory(id);
        return View(pet);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var ownerId = CurrentOwnerId();
        if (ownerId is null)
        {
            return Challenge();
        }

        var pet = await database.Pets
            .FirstOrDefaultAsync(candidate => candidate.Id == id && candidate.OwnerId == ownerId);
        if (pet is null)
        {
            return NotFound();
        }

        if (await HasHealthHistory(id))
        {
            TempData["Error"] = "Aşı veya randevu geçmişi olan hayvan silinemez.";
            return RedirectToAction(nameof(Delete), new { id });
        }

        var photoFileName = pet.PhotoFileName;
        database.Pets.Remove(pet);
        try
        {
            await database.SaveChangesAsync();
        }
        catch (DbUpdateException exception)
        {
            logger.LogWarning(exception, "Pet deletion was blocked by related history for pet {PetId}.", id);
            TempData["Error"] = "İlişkili sağlık geçmişi bulunan hayvan silinemez.";
            return RedirectToAction(nameof(Delete), new { id });
        }

        await TryDeletePhotoAsync(photoFileName);
        TempData["Success"] = "Evcil hayvan silindi.";
        return RedirectToAction(nameof(Index));
    }

    private string? CurrentOwnerId()
        => User.FindFirstValue(ClaimTypes.NameIdentifier);

    private async Task<bool> HasHealthHistory(int petId)
    {
        if (await database.VaccinationRecords.AsNoTracking().AnyAsync(record => record.PetId == petId))
        {
            return true;
        }

        return await database.Appointments.AsNoTracking().AnyAsync(appointment => appointment.PetId == petId);
    }

    private async Task<IReadOnlyList<VaccinationListItemViewModel>> GetPetVaccinations(int petId, string ownerId)
    {
        var records = await database.VaccinationRecords.AsNoTracking()
            .Where(record => record.PetId == petId && record.Pet.OwnerId == ownerId)
            .OrderByDescending(record => record.VaccinationDate)
            .Select(record => new VaccinationListItemViewModel
            {
                Id = record.Id,
                PetId = record.PetId,
                PetName = record.Pet.Name,
                VaccineName = record.VaccineName,
                VaccinationDate = record.VaccinationDate,
                NextDoseDate = record.NextDoseDate,
                Notes = record.Notes,
                VeterinarianName = record.Veterinarian.ApplicationUser.FirstName
                    + " "
                    + record.Veterinarian.ApplicationUser.LastName
            })
            .ToListAsync();

        return VaccinationSchedule.ApplyStatuses(records, IstanbulDate.Today);
    }

    private async Task TryDeletePhotoAsync(string? fileName)
    {
        if (fileName is null)
        {
            return;
        }

        try
        {
            photos.Delete(fileName);
        }
        catch (IOException exception)
        {
            logger.LogError(exception, "Unable to remove unused pet photo {PhotoFileName}.", fileName);
        }
        catch (UnauthorizedAccessException exception)
        {
            logger.LogError(exception, "Access denied while removing unused pet photo {PhotoFileName}.", fileName);
        }
    }
}
