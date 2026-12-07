using System.ComponentModel.DataAnnotations;

namespace Vet360.Web.Models.Entities;

public class VeterinarianSpecialization
{
    [Range(1, int.MaxValue, ErrorMessage = "Veteriner seçimi zorunludur.")]
    public int VeterinarianId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Uzmanlık alanı seçimi zorunludur.")]
    public int SpecializationId { get; set; }

    public Veterinarian Veterinarian { get; set; } = null!;

    public Specialization Specialization { get; set; } = null!;
}
