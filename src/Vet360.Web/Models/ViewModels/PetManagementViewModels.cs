namespace Vet360.Web.Models.ViewModels;

public class PetListItemViewModel
{
    public int Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public string Species { get; init; } = string.Empty;

    public string Breed { get; init; } = string.Empty;

    public DateOnly BirthDate { get; init; }

    public decimal Weight { get; init; }

    public string? PhotoFileName { get; init; }

    public string Age { get; set; } = string.Empty;

    public string OwnerName { get; init; } = string.Empty;
}

public sealed class PetDetailsViewModel : PetListItemViewModel
{
    public IReadOnlyList<VaccinationListItemViewModel> Vaccinations { get; set; } = [];
}

public sealed class MemberVaccinationsViewModel
{
    public IReadOnlyList<VaccinationListItemViewModel> Records { get; init; } = [];
}
