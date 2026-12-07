using System.ComponentModel.DataAnnotations;

namespace Vet360.Web.Models.Entities;

public class ExaminationNote : IValidatableObject
{
    public int Id { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Randevu seçimi zorunludur.")]
    public int AppointmentId { get; set; }

    [Required(ErrorMessage = "Muayene notu zorunludur.")]
    [StringLength(4000, ErrorMessage = "Muayene notu en fazla 4000 karakter olabilir.")]
    public string Notes { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? UpdatedAt { get; set; }

    public Appointment Appointment { get; set; } = null!;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (CreatedAt == default)
        {
            yield return new ValidationResult(
                "Muayene notu oluşturulma zamanı zorunludur.",
                [nameof(CreatedAt)]);
        }

        if (CreatedAt.Offset != TimeSpan.Zero
            || UpdatedAt.HasValue && UpdatedAt.Value.Offset != TimeSpan.Zero)
        {
            yield return new ValidationResult(
                "Muayene notu zamanları UTC olarak girilmelidir.",
                [nameof(CreatedAt), nameof(UpdatedAt)]);
        }
    }
}
