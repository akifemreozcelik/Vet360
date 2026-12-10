using System.ComponentModel.DataAnnotations;

namespace Vet360.Web.Models.ViewModels;

public class ServiceViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Hizmet adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Hizmet adı en fazla 100 karakter olabilir.")]
    [Display(Name = "Hizmet adı")]
    public string Name { get; set; } = string.Empty;

    [StringLength(1000, ErrorMessage = "Hizmet açıklaması en fazla 1000 karakter olabilir.")]
    [Display(Name = "Açıklama")]
    public string? Description { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Hizmet süresi en az 1 dakika olmalıdır.")]
    [Display(Name = "Süre (dakika)")]
    public int DurationMinutes { get; set; }

    [Required(ErrorMessage = "Hizmet ücreti zorunludur.")]
    [Display(Name = "Ücret (TL)")]
    public string Price { get; set; } = "0";

    [Display(Name = "Aktif")]
    public bool IsActive { get; set; } = true;

    public decimal ParsedPrice { get; set; }
}
