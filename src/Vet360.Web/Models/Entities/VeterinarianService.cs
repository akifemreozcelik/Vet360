using System.ComponentModel.DataAnnotations;

namespace Vet360.Web.Models.Entities;

public class VeterinarianService
{
    [Range(1, int.MaxValue, ErrorMessage = "Veteriner seçimi zorunludur.")]
    public int VeterinarianId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Hizmet seçimi zorunludur.")]
    public int ServiceId { get; set; }

    public Veterinarian Veterinarian { get; set; } = null!;

    public Service Service { get; set; } = null!;
}
