using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace Vet360.Web.Models.Entities;

public class ApplicationUser : IdentityUser
{
    [Required(ErrorMessage = "Ad alanı zorunludur.")]
    [StringLength(50, ErrorMessage = "Ad en fazla 50 karakter olabilir.")]
    public string FirstName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Soyad alanı zorunludur.")]
    [StringLength(50, ErrorMessage = "Soyad en fazla 50 karakter olabilir.")]
    public string LastName { get; set; } = string.Empty;

    public ICollection<Pet> Pets { get; set; } = new List<Pet>();

    public Veterinarian? Veterinarian { get; set; }
}
