namespace Vet360.Web.Models.ViewModels;

public class VeterinarianDetailsViewModel
{
    public int Id { get; set; }

    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string? PhoneNumber { get; set; }

    public string ProfessionalTitle { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string ClinicName { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    public bool HasHistory { get; set; }

    public IReadOnlyList<string> Specializations { get; set; } = [];

    public IReadOnlyList<VeterinarianServiceListItemViewModel> Services { get; set; } = [];

    public IReadOnlyList<VeterinarianAvailabilityListItemViewModel> Availabilities { get; set; } = [];
}

public class VeterinarianServiceListItemViewModel
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; }
}

public class VeterinarianAvailabilityListItemViewModel
{
    public int Id { get; set; }

    public DayOfWeek DayOfWeek { get; set; }

    public string DayName { get; set; } = string.Empty;

    public TimeOnly StartTime { get; set; }

    public TimeOnly EndTime { get; set; }
}
