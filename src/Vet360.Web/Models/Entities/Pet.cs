using System.ComponentModel.DataAnnotations;

namespace Vet360.Web.Models.Entities;

public class Pet : IValidatableObject
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Hayvan sahibi zorunludur.")]
    public string OwnerId { get; set; } = string.Empty;

    [Required(ErrorMessage = "Evcil hayvan adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Evcil hayvan adı en fazla 100 karakter olabilir.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tür alanı zorunludur.")]
    [StringLength(50, ErrorMessage = "Tür en fazla 50 karakter olabilir.")]
    public string Species { get; set; } = string.Empty;

    [Required(ErrorMessage = "Irk alanı zorunludur.")]
    [StringLength(100, ErrorMessage = "Irk en fazla 100 karakter olabilir.")]
    public string Breed { get; set; } = string.Empty;

    [Required(ErrorMessage = "Doğum tarihi zorunludur.")]
    public DateOnly? BirthDate { get; set; }

    [Required(ErrorMessage = "Ağırlık alanı zorunludur.")]
    [Range(
        typeof(decimal),
        "0.01",
        "99999.99",
        ErrorMessage = "Ağırlık 0'dan büyük ve en fazla 99.999,99 kg olmalıdır.",
        ParseLimitsInInvariantCulture = true,
        ConvertValueInInvariantCulture = true)]
    public decimal? Weight { get; set; }

    [StringLength(100, ErrorMessage = "Fotoğraf dosya adı en fazla 100 karakter olabilir.")]
    public string? PhotoFileName { get; set; }

    public ApplicationUser Owner { get; set; } = null!;

    public ICollection<VaccinationRecord> VaccinationRecords { get; set; } = new List<VaccinationRecord>();

    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (BirthDate.HasValue && BirthDate.Value > DateOnly.FromDateTime(DateTime.UtcNow))
        {
            yield return new ValidationResult(
                "Doğum tarihi gelecekte olamaz.",
                [nameof(BirthDate)]);
        }
    }
}
