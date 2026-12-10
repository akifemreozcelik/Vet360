using System.ComponentModel.DataAnnotations;

namespace Vet360.Web.Models.ViewModels;

public class ClinicViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Klinik adı zorunludur.")]
    [StringLength(150, ErrorMessage = "Klinik adı en fazla 150 karakter olabilir.")]
    [Display(Name = "Klinik adı")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Klinik adresi zorunludur.")]
    [StringLength(300, ErrorMessage = "Klinik adresi en fazla 300 karakter olabilir.")]
    [Display(Name = "Adres")]
    public string Address { get; set; } = string.Empty;

    [Phone(ErrorMessage = "Geçerli bir telefon numarası giriniz.")]
    [StringLength(32, ErrorMessage = "Telefon numarası en fazla 32 karakter olabilir.")]
    [Display(Name = "Telefon")]
    public string? Phone { get; set; }

    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")]
    [StringLength(254, ErrorMessage = "E-posta adresi en fazla 254 karakter olabilir.")]
    [Display(Name = "E-posta")]
    public string? Email { get; set; }
}
