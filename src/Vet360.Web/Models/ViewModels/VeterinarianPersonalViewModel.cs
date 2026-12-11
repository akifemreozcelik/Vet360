namespace Vet360.Web.Models.ViewModels;

public class VeterinarianPersonalViewModel
{
    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string? PhoneNumber { get; set; }

    public string ProfessionalTitle { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string ClinicName { get; set; } = string.Empty;

    public IReadOnlyList<string> Specializations { get; set; } = [];

    public IReadOnlyList<VeterinarianServiceListItemViewModel> Services { get; set; } = [];

    public IReadOnlyList<VeterinarianAvailabilityListItemViewModel> Availabilities { get; set; } = [];
}
