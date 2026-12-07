using System.ComponentModel.DataAnnotations;

namespace Vet360.Web.Models.Entities;

public class Veterinarian
{
    public int Id { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Klinik seçimi zorunludur.")]
    public int ClinicId { get; set; }

    [Required(ErrorMessage = "Kullanıcı bağlantısı zorunludur.")]
    public string ApplicationUserId { get; set; } = string.Empty;

    [Required(ErrorMessage = "Mesleki unvan zorunludur.")]
    [StringLength(100, ErrorMessage = "Mesleki unvan en fazla 100 karakter olabilir.")]
    public string ProfessionalTitle { get; set; } = string.Empty;

    [StringLength(1000, ErrorMessage = "Açıklama en fazla 1000 karakter olabilir.")]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    public Clinic Clinic { get; set; } = null!;

    public ApplicationUser ApplicationUser { get; set; } = null!;

    public ICollection<VeterinarianSpecialization> VeterinarianSpecializations { get; set; } = new List<VeterinarianSpecialization>();

    public ICollection<VeterinarianService> VeterinarianServices { get; set; } = new List<VeterinarianService>();

    public ICollection<VeterinarianAvailability> Availabilities { get; set; } = new List<VeterinarianAvailability>();

    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();

    public ICollection<VaccinationRecord> VaccinationRecords { get; set; } = new List<VaccinationRecord>();
}
