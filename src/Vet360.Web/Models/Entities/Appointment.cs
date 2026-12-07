using System.ComponentModel.DataAnnotations;
using Vet360.Web.Models.Enums;

namespace Vet360.Web.Models.Entities;

public class Appointment : IValidatableObject
{
    public int Id { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Evcil hayvan seçimi zorunludur.")]
    public int PetId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Veteriner seçimi zorunludur.")]
    public int VeterinarianId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Hizmet seçimi zorunludur.")]
    public int ServiceId { get; set; }

    public DateTimeOffset StartDateTime { get; set; }

    public DateTimeOffset EndDateTime { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Randevu süresi en az 1 dakika olmalıdır.")]
    public int DurationMinutes { get; set; }

    [Range(
        typeof(decimal),
        "0",
        "99999999.99",
        ErrorMessage = "Randevu ücreti 0 ile 99.999.999,99 arasında olmalıdır.",
        ParseLimitsInInvariantCulture = true,
        ConvertValueInInvariantCulture = true)]
    public decimal Price { get; set; }

    [EnumDataType(typeof(AppointmentStatus), ErrorMessage = "Geçerli bir randevu durumu seçilmelidir.")]
    public AppointmentStatus Status { get; set; } = AppointmentStatus.Pending;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Pet Pet { get; set; } = null!;

    public Veterinarian Veterinarian { get; set; } = null!;

    public Service Service { get; set; } = null!;

    public ExaminationNote? ExaminationNote { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (StartDateTime == default)
        {
            yield return new ValidationResult(
                "Randevu başlangıç zamanı zorunludur.",
                [nameof(StartDateTime)]);
        }

        if (EndDateTime == default)
        {
            yield return new ValidationResult(
                "Randevu bitiş zamanı zorunludur.",
                [nameof(EndDateTime)]);
        }

        if (EndDateTime <= StartDateTime)
        {
            yield return new ValidationResult(
                "Randevu bitiş zamanı başlangıç zamanından sonra olmalıdır.",
                [nameof(EndDateTime)]);
        }

        if (StartDateTime != default
            && EndDateTime > StartDateTime
            && DurationMinutes > 0
            && EndDateTime != StartDateTime.AddMinutes(DurationMinutes))
        {
            yield return new ValidationResult(
                "Randevu bitiş zamanı, başlangıç zamanı ve süre ile uyumlu olmalıdır.",
                [nameof(EndDateTime), nameof(DurationMinutes)]);
        }

        if (CreatedAt == default)
        {
            yield return new ValidationResult(
                "Randevu oluşturulma zamanı zorunludur.",
                [nameof(CreatedAt)]);
        }

        if (StartDateTime != default && StartDateTime.Offset != TimeSpan.Zero
            || EndDateTime != default && EndDateTime.Offset != TimeSpan.Zero
            || CreatedAt.Offset != TimeSpan.Zero)
        {
            yield return new ValidationResult(
                "Randevu zamanları UTC olarak girilmelidir.",
                [nameof(StartDateTime), nameof(EndDateTime), nameof(CreatedAt)]);
        }
    }
}
