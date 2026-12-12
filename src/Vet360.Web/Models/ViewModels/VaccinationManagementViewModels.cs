using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using Vet360.Web.Services;

namespace Vet360.Web.Models.ViewModels;

public sealed class VaccinationFormViewModel : IValidatableObject
{
    public int Id { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Evcil hayvan seçimi zorunludur.")]
    [Display(Name = "Evcil hayvan")]
    public int PetId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Veteriner seçimi zorunludur.")]
    [Display(Name = "Veteriner")]
    public int VeterinarianId { get; set; }

    [Required(ErrorMessage = "Aşı adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Aşı adı en fazla 100 karakter olabilir.")]
    [Display(Name = "Aşı adı")]
    public string VaccineName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Aşı tarihi zorunludur.")]
    [DataType(DataType.Date)]
    [Display(Name = "Uygulama tarihi")]
    public DateOnly? VaccinationDate { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Sonraki doz tarihi")]
    public DateOnly? NextDoseDate { get; set; }

    [StringLength(2000, ErrorMessage = "Notlar en fazla 2000 karakter olabilir.")]
    [Display(Name = "Notlar")]
    public string? Notes { get; set; }

    public IReadOnlyList<SelectListItem> Pets { get; set; } = [];

    public IReadOnlyList<SelectListItem> Veterinarians { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (VaccinationDate.HasValue && VaccinationDate.Value > IstanbulDate.Today)
        {
            yield return new ValidationResult(
                "Uygulama tarihi gelecekte olamaz.",
                [nameof(VaccinationDate)]);
        }

        if (VaccinationDate.HasValue
            && NextDoseDate.HasValue
            && NextDoseDate.Value <= VaccinationDate.Value)
        {
            yield return new ValidationResult(
                "Sonraki doz tarihi uygulama tarihinden sonra olmalıdır.",
                [nameof(NextDoseDate)]);
        }
    }
}

public sealed class VaccinationListItemViewModel
{
    public int Id { get; init; }

    public int PetId { get; init; }

    public string PetName { get; init; } = string.Empty;

    public string VaccineName { get; init; } = string.Empty;

    public DateOnly VaccinationDate { get; init; }

    public DateOnly? NextDoseDate { get; init; }

    public string? Notes { get; init; }

    public string VeterinarianName { get; init; } = string.Empty;

    public string Status { get; set; } = string.Empty;
}

public sealed class MemberDashboardViewModel
{
    public string DisplayName { get; init; } = string.Empty;

    public int PetCount { get; init; }

    public int VaccinationCount { get; init; }

    public int UpcomingVaccinationCount { get; init; }

    public int OverdueVaccinationCount { get; init; }

    public IReadOnlyList<PetListItemViewModel> Pets { get; init; } = [];

    public IReadOnlyList<VaccinationListItemViewModel> UpcomingVaccinations { get; init; } = [];

    public IReadOnlyList<VaccinationListItemViewModel> OverdueVaccinations { get; init; } = [];
}
