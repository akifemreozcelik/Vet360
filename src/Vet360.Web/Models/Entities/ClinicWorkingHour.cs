using System.ComponentModel.DataAnnotations;

namespace Vet360.Web.Models.Entities;

public class ClinicWorkingHour : IValidatableObject
{
    public int Id { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Klinik seçimi zorunludur.")]
    public int ClinicId { get; set; }

    [EnumDataType(typeof(DayOfWeek), ErrorMessage = "Haftanın geçerli bir günü seçilmelidir.")]
    public DayOfWeek DayOfWeek { get; set; }

    public TimeOnly StartTime { get; set; }

    public TimeOnly EndTime { get; set; }

    public bool IsClosed { get; set; }

    public Clinic Clinic { get; set; } = null!;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!IsClosed && EndTime <= StartTime)
        {
            yield return new ValidationResult(
                "Kapanış saati açılış saatinden sonra olmalıdır.",
                [nameof(EndTime)]);
        }
    }
}
