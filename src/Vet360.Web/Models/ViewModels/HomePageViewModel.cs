namespace Vet360.Web.Models.ViewModels;

public sealed class HomePageViewModel
{
    public IReadOnlyList<HomeServiceViewModel> Services { get; init; } = [];
    public IReadOnlyList<HomeVeterinarianViewModel> Veterinarians { get; init; } = [];
    public IReadOnlyList<HomeClinicViewModel> Clinics { get; init; } = [];
}

public sealed record HomeServiceViewModel(string Name, string? Description, int DurationMinutes, decimal Price);
public sealed record HomeVeterinarianViewModel(string FullName, string ProfessionalTitle, IReadOnlyList<string> Specializations);
public sealed record HomeWorkingHourViewModel(DayOfWeek DayOfWeek, TimeOnly StartTime, TimeOnly EndTime, bool IsClosed);
public sealed record HomeClinicViewModel(string Name, string Address, string? Phone, string? Email, IReadOnlyList<HomeWorkingHourViewModel> WorkingHours);
