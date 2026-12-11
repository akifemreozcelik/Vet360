using System.ComponentModel.DataAnnotations;

namespace Vet360.Web.Models.ViewModels;

public class VeterinarianAvailabilityViewModel : IValidatableObject
{
    [EnumDataType(typeof(DayOfWeek), ErrorMessage = "Haftanın geçerli bir günü seçilmelidir.")]
    [Display(Name = "Gün")]
    public DayOfWeek DayOfWeek { get; set; }

    [Required(ErrorMessage = "Başlangıç saati zorunludur.")]
    [Display(Name = "Başlangıç saati")]
    public TimeOnly? StartTime { get; set; }

    [Required(ErrorMessage = "Bitiş saati zorunludur.")]
    [Display(Name = "Bitiş saati")]
    public TimeOnly? EndTime { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (StartTime.HasValue && EndTime.HasValue && EndTime.Value <= StartTime.Value)
        {
            yield return new ValidationResult(
                "Bitiş saati başlangıç saatinden sonra olmalıdır.",
                [nameof(EndTime)]);
        }
    }
}

public class VeterinarianAvailabilityPageViewModel
{
    public int VeterinarianId { get; set; }

    public string VeterinarianName { get; set; } = string.Empty;

    public VeterinarianAvailabilityViewModel NewAvailability { get; set; } = new();

    public IReadOnlyList<VeterinarianAvailabilityListItemViewModel> Availabilities { get; set; } = [];
}
