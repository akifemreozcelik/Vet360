using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Vet360.Web.Authorization;
using Vet360.Web.Data;
using Vet360.Web.Models.ViewModels;

namespace Vet360.Web.Controllers;

[Authorize(Roles = RoleNames.Veterinarian)]
public class VeterinarianController(ApplicationDbContext database) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null)
        {
            return Forbid();
        }

        var veterinarian = await database.Veterinarians.AsNoTracking()
            .Where(candidate => candidate.ApplicationUserId == userId && candidate.IsActive)
            .Include(candidate => candidate.ApplicationUser)
            .Include(candidate => candidate.Clinic)
            .Include(candidate => candidate.VeterinarianSpecializations)
                .ThenInclude(mapping => mapping.Specialization)
            .Include(candidate => candidate.VeterinarianServices)
                .ThenInclude(mapping => mapping.Service)
            .Include(candidate => candidate.Availabilities)
            .AsSplitQuery()
            .FirstOrDefaultAsync();
        if (veterinarian is null)
        {
            return Forbid();
        }

        var model = new VeterinarianPersonalViewModel
        {
            FirstName = veterinarian.ApplicationUser.FirstName,
            LastName = veterinarian.ApplicationUser.LastName,
            Email = veterinarian.ApplicationUser.Email ?? string.Empty,
            PhoneNumber = veterinarian.ApplicationUser.PhoneNumber,
            ProfessionalTitle = veterinarian.ProfessionalTitle,
            Description = veterinarian.Description,
            ClinicName = veterinarian.Clinic.Name,
            Specializations = veterinarian.VeterinarianSpecializations
                .Select(mapping => mapping.Specialization.Name)
                .OrderBy(name => name)
                .ToList(),
            Services = veterinarian.VeterinarianServices
                .Select(mapping => new VeterinarianServiceListItemViewModel
                {
                    Id = mapping.ServiceId,
                    Name = mapping.Service.Name,
                    IsActive = mapping.Service.IsActive
                })
                .OrderBy(service => service.Name)
                .ToList(),
            Availabilities = veterinarian.Availabilities
                .Select(availability => new VeterinarianAvailabilityListItemViewModel
                {
                    Id = availability.Id,
                    DayOfWeek = availability.DayOfWeek,
                    DayName = GetTurkishDayName(availability.DayOfWeek),
                    StartTime = availability.StartTime,
                    EndTime = availability.EndTime
                })
                .OrderBy(availability => availability.DayOfWeek)
                .ThenBy(availability => availability.StartTime)
                .ToList()
        };

        return View(model);
    }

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
