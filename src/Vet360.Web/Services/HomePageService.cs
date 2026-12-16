using Microsoft.EntityFrameworkCore;
using Vet360.Web.Data;
using Vet360.Web.Models.ViewModels;

namespace Vet360.Web.Services;

public interface IHomePageService
{
    Task<HomePageViewModel> GetAsync(CancellationToken cancellationToken = default);
}

public sealed class HomePageService(ApplicationDbContext database) : IHomePageService
{
    public async Task<HomePageViewModel> GetAsync(CancellationToken cancellationToken = default)
    {
        var services = await database.Services.AsNoTracking().Where(x => x.IsActive)
            .OrderBy(x => x.Name).Select(x => new HomeServiceViewModel(x.Name, x.Description, x.DurationMinutes, x.Price)).ToListAsync(cancellationToken);
        var veterinarians = await database.Veterinarians.AsNoTracking().Where(x => x.IsActive)
            .OrderBy(x => x.ApplicationUser.FirstName).ThenBy(x => x.ApplicationUser.LastName)
            .Select(x => new HomeVeterinarianViewModel(
                x.ApplicationUser.FirstName + " " + x.ApplicationUser.LastName,
                x.ProfessionalTitle,
                x.VeterinarianSpecializations.OrderBy(y => y.Specialization.Name).Select(y => y.Specialization.Name).ToList()))
            .ToListAsync(cancellationToken);
        var clinics = await database.Clinics.AsNoTracking().OrderBy(x => x.Name)
            .Select(x => new HomeClinicViewModel(x.Name, x.Address, x.Phone, x.Email,
                x.WorkingHours.OrderBy(y => y.DayOfWeek).Select(y => new HomeWorkingHourViewModel(y.DayOfWeek, y.StartTime, y.EndTime, y.IsClosed)).ToList()))
            .ToListAsync(cancellationToken);
        return new HomePageViewModel { Services = services, Veterinarians = veterinarians, Clinics = clinics };
    }
}
