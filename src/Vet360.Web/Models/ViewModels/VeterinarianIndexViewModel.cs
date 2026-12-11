namespace Vet360.Web.Models.ViewModels;

public class VeterinarianIndexViewModel
{
    public string? Search { get; set; }

    public bool? Active { get; set; }

    public string? Sort { get; set; }

    public IReadOnlyList<VeterinarianListItemViewModel> Veterinarians { get; set; } = [];
}

public class VeterinarianListItemViewModel
{
    public int Id { get; set; }

    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string ProfessionalTitle { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    public IReadOnlyList<string> Specializations { get; set; } = [];
}
