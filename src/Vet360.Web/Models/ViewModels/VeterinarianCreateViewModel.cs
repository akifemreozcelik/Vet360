using System.ComponentModel.DataAnnotations;

namespace Vet360.Web.Models.ViewModels;

public class VeterinarianCreateViewModel
{
    [Required(ErrorMessage = "Ad zorunludur.")]
    [StringLength(50, ErrorMessage = "Ad en fazla 50 karakter olabilir.")]
    [Display(Name = "Ad")]
    public string FirstName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Soyad zorunludur.")]
    [StringLength(50, ErrorMessage = "Soyad en fazla 50 karakter olabilir.")]
    [Display(Name = "Soyad")]
    public string LastName { get; set; } = string.Empty;

    [Required(ErrorMessage = "E-posta adresi zorunludur.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")]
    [StringLength(254, ErrorMessage = "E-posta adresi en fazla 254 karakter olabilir.")]
    [Display(Name = "E-posta")]
    public string Email { get; set; } = string.Empty;

    [Phone(ErrorMessage = "Geçerli bir telefon numarası giriniz.")]
    [StringLength(32, ErrorMessage = "Telefon numarası en fazla 32 karakter olabilir.")]
    [Display(Name = "Telefon")]
    public string? PhoneNumber { get; set; }

    [Required(ErrorMessage = "Mesleki unvan zorunludur.")]
    [StringLength(100, ErrorMessage = "Mesleki unvan en fazla 100 karakter olabilir.")]
    [Display(Name = "Mesleki unvan")]
    public string ProfessionalTitle { get; set; } = string.Empty;

    [StringLength(1000, ErrorMessage = "Açıklama en fazla 1000 karakter olabilir.")]
    [Display(Name = "Açıklama")]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Parola zorunludur.")]
    [DataType(DataType.Password)]
    [StringLength(100, MinimumLength = 10, ErrorMessage = "Parola en az 10 karakter olmalıdır.")]
    [Display(Name = "Geçici parola")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Parola doğrulaması zorunludur.")]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Parola ve doğrulaması eşleşmiyor.")]
    [Display(Name = "Parola doğrulama")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
