using System.ComponentModel.DataAnnotations;

namespace Vet360.Web.Models.Entities;

public class Service
{
    public int Id { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Klinik seçimi zorunludur.")]
    public int ClinicId { get; set; }

    [Required(ErrorMessage = "Hizmet adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Hizmet adı en fazla 100 karakter olabilir.")]
    public string Name { get; set; } = string.Empty;

    [StringLength(1000, ErrorMessage = "Hizmet açıklaması en fazla 1000 karakter olabilir.")]
    public string? Description { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Hizmet süresi en az 1 dakika olmalıdır.")]
    public int DurationMinutes { get; set; }

    [Range(
        typeof(decimal),
        "0",
        "99999999.99",
        ErrorMessage = "Hizmet ücreti 0 ile 99.999.999,99 arasında olmalıdır.",
        ParseLimitsInInvariantCulture = true,
        ConvertValueInInvariantCulture = true)]
    public decimal Price { get; set; }

    public bool IsActive { get; set; } = true;

    public Clinic Clinic { get; set; } = null!;

    public ICollection<VeterinarianService> VeterinarianServices { get; set; } = new List<VeterinarianService>();

    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
}
