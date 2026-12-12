using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Vet360.Web.Authorization;
using Vet360.Web.Data;
using Vet360.Web.Models.ViewModels;
using Vet360.Web.Services;

namespace Vet360.Web.Controllers;

[Authorize(Roles = RoleNames.Member)]
public class MemberController(ApplicationDbContext database) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return Challenge();
        }

        var today = IstanbulDate.Today;
        var pets = await database.Pets.AsNoTracking()
            .Where(pet => pet.OwnerId == ownerId)
            .OrderBy(pet => pet.Name)
            .Select(pet => new PetListItemViewModel
            {
                Id = pet.Id,
                Name = pet.Name,
                Species = pet.Species,
                Breed = pet.Breed,
                BirthDate = pet.BirthDate!.Value,
                Weight = pet.Weight!.Value,
                PhotoFileName = pet.PhotoFileName,
                Age = string.Empty
            })
            .ToListAsync();

        foreach (var pet in pets)
        {
            pet.Age = PetAgeFormatter.Format(pet.BirthDate, today);
        }

        var records = await GetOwnedVaccinations(ownerId).ToListAsync();
        var scheduled = VaccinationSchedule.ApplyStatuses(records, today);
        var upcoming = scheduled
            .Where(record => record.Status is "Bugün" or "Yaklaşan")
            .OrderBy(record => record.NextDoseDate)
            .ToList();
        var overdue = scheduled
            .Where(record => record.Status == "Gecikmiş")
            .OrderBy(record => record.NextDoseDate)
            .ToList();

        var model = new MemberDashboardViewModel
        {
            DisplayName = User.FindFirst("first_name")?.Value
                ?? User.Identity?.Name
                ?? "Üye",
            PetCount = pets.Count,
            VaccinationCount = records.Count,
            UpcomingVaccinationCount = upcoming.Count,
            OverdueVaccinationCount = overdue.Count,
            Pets = pets,
            UpcomingVaccinations = upcoming,
            OverdueVaccinations = overdue
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Vaccinations()
    {
        var ownerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return Challenge();
        }

        var records = await GetOwnedVaccinations(ownerId)
            .OrderByDescending(record => record.VaccinationDate)
            .ThenBy(record => record.PetName)
            .ToListAsync();

        return View(new MemberVaccinationsViewModel
        {
            Records = VaccinationSchedule.ApplyStatuses(records, IstanbulDate.Today)
        });
    }

    private IQueryable<VaccinationListItemViewModel> GetOwnedVaccinations(string ownerId)
        => database.VaccinationRecords.AsNoTracking()
            .Where(record => record.Pet.OwnerId == ownerId)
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
            });
}
