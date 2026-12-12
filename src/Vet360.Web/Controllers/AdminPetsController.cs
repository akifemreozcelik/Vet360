using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Vet360.Web.Authorization;
using Vet360.Web.Data;
using Vet360.Web.Models.Entities;
using Vet360.Web.Models.ViewModels;
using Vet360.Web.Services;

namespace Vet360.Web.Controllers;

[Authorize(Roles = RoleNames.Admin)]
public class AdminPetsController(
    ApplicationDbContext database,
    UserManager<ApplicationUser> userManager,
    PetPhotoStorage photos,
    ILogger<AdminPetsController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? search, string? species, string? owner)
    {
        var query = database.Pets.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(pet => EF.Functions.ILike(pet.Name, $"%{term}%"));
        }

        if (!string.IsNullOrWhiteSpace(species))
        {
            var term = species.Trim();
            query = query.Where(pet => EF.Functions.ILike(pet.Species, $"%{term}%"));
        }

        if (!string.IsNullOrWhiteSpace(owner))
        {
            var term = owner.Trim();
            query = query.Where(pet =>
                EF.Functions.ILike(pet.Owner.FirstName + " " + pet.Owner.LastName, $"%{term}%")
                || EF.Functions.ILike(pet.Owner.Email!, $"%{term}%"));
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
                PhotoFileName = pet.PhotoFileName,
                OwnerName = pet.Owner.FirstName + " " + pet.Owner.LastName
            })
            .ToListAsync();

        foreach (var pet in pets)
        {
            pet.Age = PetAgeFormatter.Format(pet.BirthDate, today);
        }

        ViewBag.Search = search;
        ViewBag.Species = species;
        ViewBag.Owner = owner;
        return View(pets);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var pet = await database.Pets.AsNoTracking()
            .Where(candidate => candidate.Id == id)
            .Select(candidate => new PetDetailsViewModel
            {
                Id = candidate.Id,
                Name = candidate.Name,
                Species = candidate.Species,
                Breed = candidate.Breed,
                BirthDate = candidate.BirthDate!.Value,
                Weight = candidate.Weight!.Value,
                PhotoFileName = candidate.PhotoFileName,
                OwnerName = candidate.Owner.FirstName + " " + candidate.Owner.LastName
            })
            .FirstOrDefaultAsync();
        if (pet is null)
        {
            return NotFound();
        }

        pet.Age = PetAgeFormatter.Format(pet.BirthDate, IstanbulDate.Today);
        pet.Vaccinations = await GetPetVaccinations(id);
        return View(pet);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var model = new AdminPetCreateViewModel();
        await PopulateMembersAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(6_000_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 6_000_000)]
    public async Task<IActionResult> Create(AdminPetCreateViewModel model, CancellationToken cancellationToken)
    {
        ApplicationUser? owner = null;
        if (!string.IsNullOrWhiteSpace(model.OwnerId))
        {
            owner = await userManager.FindByIdAsync(model.OwnerId);
            if (owner is null
                || !await userManager.IsInRoleAsync(owner, RoleNames.Member)
                || await userManager.IsInRoleAsync(owner, RoleNames.Admin)
                || await userManager.IsInRoleAsync(owner, RoleNames.Veterinarian))
            {
                ModelState.AddModelError(nameof(model.OwnerId), "Yalnız geçerli bir üye hesabı seçilebilir.");
            }
        }

        if (!ModelState.IsValid)
        {
            await PopulateMembersAsync(model);
            return View(model);
        }

        var pet = new Pet
        {
            OwnerId = owner!.Id,
            Name = model.Name.Trim(),
            Species = model.Species.Trim(),
            Breed = model.Breed.Trim(),
            BirthDate = model.BirthDate,
            Weight = model.Weight
        };

        var newPhoto = await SavePhotoAsync(model.Photo, cancellationToken);
        if (model.Photo is not null && newPhoto is null)
        {
            await PopulateMembersAsync(model);
            return View(model);
        }

        pet.PhotoFileName = newPhoto;
        database.Pets.Add(pet);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            logger.LogError(exception, "Admin pet creation failed for owner {OwnerId}.", owner.Id);
            await TryDeletePhotoAsync(newPhoto);
            ModelState.AddModelError(string.Empty, "Evcil hayvan kaydedilemedi. Bilgileri kontrol edip tekrar deneyin.");
            await PopulateMembersAsync(model);
            return View(model);
        }

        TempData["Success"] = "Evcil hayvan kaydı oluşturuldu.";
        return RedirectToAction(nameof(Details), new { id = pet.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var pet = await database.Pets.AsNoTracking().FirstOrDefaultAsync(candidate => candidate.Id == id);
        if (pet is null)
        {
            return NotFound();
        }

        return View(ToForm(pet));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(6_000_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 6_000_000)]
    public async Task<IActionResult> Edit(int id, PetFormViewModel model, CancellationToken cancellationToken)
    {
        var pet = await database.Pets.FirstOrDefaultAsync(candidate => candidate.Id == id);
        if (pet is null)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var newPhoto = await SavePhotoAsync(model.Photo, cancellationToken);
        if (model.Photo is not null && newPhoto is null)
        {
            return View(model);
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
            logger.LogError(exception, "Admin pet update failed for pet {PetId}.", id);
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
        var pet = await database.Pets.AsNoTracking()
            .Where(candidate => candidate.Id == id)
            .Select(candidate => new PetListItemViewModel
            {
                Id = candidate.Id,
                Name = candidate.Name,
                Species = candidate.Species,
                Breed = candidate.Breed,
                BirthDate = candidate.BirthDate!.Value,
                Weight = candidate.Weight!.Value,
                PhotoFileName = candidate.PhotoFileName,
                OwnerName = candidate.Owner.FirstName + " " + candidate.Owner.LastName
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
        var pet = await database.Pets.FirstOrDefaultAsync(candidate => candidate.Id == id);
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
            logger.LogWarning(exception, "Admin pet deletion was blocked by related history for pet {PetId}.", id);
            TempData["Error"] = "İlişkili sağlık geçmişi bulunan hayvan silinemez.";
            return RedirectToAction(nameof(Delete), new { id });
        }

        await TryDeletePhotoAsync(photoFileName);
        TempData["Success"] = "Evcil hayvan silindi.";
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateMembersAsync(AdminPetCreateViewModel model)
    {
        var members = await userManager.GetUsersInRoleAsync(RoleNames.Member);
        model.Members = members
            .OrderBy(user => user.FirstName)
            .ThenBy(user => user.LastName)
            .Select(user => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem(
                $"{user.FirstName} {user.LastName} ({user.Email})",
                user.Id))
            .ToList();
    }

    private async Task<string?> SavePhotoAsync(IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null)
        {
            return null;
        }

        try
        {
            return await photos.SaveAsync(file, cancellationToken);
        }
        catch (InvalidPetPhotoException exception)
        {
            ModelState.AddModelError(nameof(PetFormViewModel.Photo), exception.Message);
        }
        catch (IOException exception)
        {
            logger.LogError(exception, "Admin pet photo storage failed.");
            ModelState.AddModelError(nameof(PetFormViewModel.Photo), "Fotoğraf güvenli biçimde kaydedilemedi.");
        }
        catch (UnauthorizedAccessException exception)
        {
            logger.LogError(exception, "Admin pet photo storage access was denied.");
            ModelState.AddModelError(nameof(PetFormViewModel.Photo), "Fotoğraf güvenli biçimde kaydedilemedi.");
        }

        return null;
    }

    private async Task<bool> HasHealthHistory(int petId)
    {
        if (await database.VaccinationRecords.AsNoTracking().AnyAsync(record => record.PetId == petId))
        {
            return true;
        }

        return await database.Appointments.AsNoTracking().AnyAsync(appointment => appointment.PetId == petId);
    }

    private async Task<IReadOnlyList<VaccinationListItemViewModel>> GetPetVaccinations(int petId)
    {
        var records = await database.VaccinationRecords.AsNoTracking()
            .Where(record => record.PetId == petId)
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

    private static PetFormViewModel ToForm(Pet pet) => new()
    {
        Name = pet.Name,
        Species = pet.Species,
        Breed = pet.Breed,
        BirthDate = pet.BirthDate,
        Weight = pet.Weight
    };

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
            logger.LogError(exception, "Unable to remove unused admin pet photo {PhotoFileName}.", fileName);
        }
        catch (UnauthorizedAccessException exception)
        {
            logger.LogError(exception, "Access denied while removing unused admin pet photo {PhotoFileName}.", fileName);
        }
    }
}
