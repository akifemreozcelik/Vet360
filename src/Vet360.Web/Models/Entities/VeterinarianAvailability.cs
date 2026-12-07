using System.ComponentModel.DataAnnotations;

namespace Vet360.Web.Models.Entities;

public class VeterinarianAvailability : IValidatableObject
{
    public int Id { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Veteriner seçimi zorunludur.")]
    public int VeterinarianId { get; set; }

    [EnumDataType(typeof(DayOfWeek), ErrorMessage = "Haftanın geçerli bir günü seçilmelidir.")]
    public DayOfWeek DayOfWeek { get; set; }

    public TimeOnly StartTime { get; set; }

    public TimeOnly EndTime { get; set; }

    public Veterinarian Veterinarian { get; set; } = null!;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (EndTime <= StartTime)
        {
            yield return new ValidationResult(
                "Müsaitlik bitiş saati başlangıç saatinden sonra olmalıdır.",
                [nameof(EndTime)]);
        }
    }
}
