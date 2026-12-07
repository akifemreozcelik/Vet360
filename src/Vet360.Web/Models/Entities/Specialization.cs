using System.ComponentModel.DataAnnotations;

namespace Vet360.Web.Models.Entities;

public class Specialization
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Uzmanlık alanı adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Uzmanlık alanı adı en fazla 100 karakter olabilir.")]
    public string Name { get; set; } = string.Empty;

    [StringLength(500, ErrorMessage = "Açıklama en fazla 500 karakter olabilir.")]
    public string? Description { get; set; }

    public ICollection<VeterinarianSpecialization> VeterinarianSpecializations { get; set; } = new List<VeterinarianSpecialization>();
}
