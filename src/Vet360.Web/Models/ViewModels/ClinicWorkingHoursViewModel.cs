using System.ComponentModel.DataAnnotations;

namespace Vet360.Web.Models.ViewModels;

public class ClinicWorkingHoursViewModel
{
    public int ClinicId { get; set; }
    public string ClinicName { get; set; } = string.Empty;
    public List<ClinicWorkingHourViewModel> Days { get; set; } = new();
}

public class ClinicWorkingHourViewModel : IValidatableObject
{
    public int Id { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public string DayName { get; set; } = string.Empty;

    [Display(Name = "Açılış saati")]
    public TimeOnly? StartTime { get; set; }

    [Display(Name = "Kapanış saati")]
    public TimeOnly? EndTime { get; set; }

    [Display(Name = "Kapalı")]
    public bool IsClosed { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (IsClosed)
        {
            yield break;
        }

        if (!StartTime.HasValue)
        {
            yield return new ValidationResult(
                "Açılış saati zorunludur.",
                [nameof(StartTime)]);
        }

        if (!EndTime.HasValue)
        {
            yield return new ValidationResult(
                "Kapanış saati zorunludur.",
                [nameof(EndTime)]);
        }

        if (StartTime.HasValue && EndTime.HasValue && EndTime.Value <= StartTime.Value)
        {
            yield return new ValidationResult(
                "Kapanış saati açılış saatinden sonra olmalıdır.",
                [nameof(EndTime)]);
        }
    }
}
