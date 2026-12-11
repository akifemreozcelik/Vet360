using System.ComponentModel.DataAnnotations;

namespace Vet360.Web.Models.ViewModels;

public class SpecializationFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Uzmanlık alanı adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Uzmanlık alanı adı en fazla 100 karakter olabilir.")]
    [Display(Name = "Uzmanlık alanı")]
    public string Name { get; set; } = string.Empty;

    [StringLength(500, ErrorMessage = "Açıklama en fazla 500 karakter olabilir.")]
    [Display(Name = "Açıklama")]
    public string? Description { get; set; }
}

public class SpecializationListItemViewModel
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public int VeterinarianCount { get; set; }
}
