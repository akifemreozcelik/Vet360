using System.ComponentModel.DataAnnotations;

namespace Vet360.Web.Models.Entities;

public class VaccinationRecord : IValidatableObject
{
    public int Id { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Evcil hayvan seçimi zorunludur.")]
    public int PetId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Veteriner seçimi zorunludur.")]
    public int VeterinarianId { get; set; }

    [Required(ErrorMessage = "Aşı adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Aşı adı en fazla 100 karakter olabilir.")]
    public string VaccineName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Aşı tarihi zorunludur.")]
    public DateOnly VaccinationDate { get; set; }

    public DateOnly? NextDoseDate { get; set; }

    [StringLength(2000, ErrorMessage = "Notlar en fazla 2000 karakter olabilir.")]
    public string? Notes { get; set; }

    public Pet Pet { get; set; } = null!;

    public Veterinarian Veterinarian { get; set; } = null!;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (VaccinationDate == default)
        {
            yield return new ValidationResult(
                "Aşı tarihi zorunludur.",
                [nameof(VaccinationDate)]);
        }

        if (NextDoseDate.HasValue && NextDoseDate.Value <= VaccinationDate)
        {
            yield return new ValidationResult(
                "Sonraki aşı tarihi uygulama tarihinden sonra olmalıdır.",
                [nameof(NextDoseDate)]);
        }
    }
}
