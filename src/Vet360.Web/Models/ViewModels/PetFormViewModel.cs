using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Vet360.Web.Services;

namespace Vet360.Web.Models.ViewModels;

public class PetFormViewModel : IValidatableObject
{
    [Required(ErrorMessage = "Evcil hayvan adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Evcil hayvan adı en fazla 100 karakter olabilir.")]
    [Display(Name = "Hayvan adı")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tür alanı zorunludur.")]
    [StringLength(50, ErrorMessage = "Tür en fazla 50 karakter olabilir.")]
    [Display(Name = "Tür")]
    public string Species { get; set; } = string.Empty;

    [Required(ErrorMessage = "Irk alanı zorunludur.")]
    [StringLength(100, ErrorMessage = "Irk en fazla 100 karakter olabilir.")]
    [Display(Name = "Irk")]
    public string Breed { get; set; } = string.Empty;

    [Required(ErrorMessage = "Doğum tarihi zorunludur.")]
    [DataType(DataType.Date)]
    [Display(Name = "Doğum tarihi")]
    public DateOnly? BirthDate { get; set; }

    [Required(ErrorMessage = "Ağırlık alanı zorunludur.")]
    [Range(
        typeof(decimal),
        "0.01",
        "99999.99",
        ErrorMessage = "Ağırlık 0'dan büyük ve en fazla 99.999,99 kg olmalıdır.",
        ParseLimitsInInvariantCulture = true,
        ConvertValueInInvariantCulture = true)]
    [DecimalPrecision(2, ErrorMessage = "Kilo en fazla iki ondalık basamak içerebilir.")]
    [ModelBinder(BinderType = typeof(TurkishDecimalModelBinder))]
    [Display(Name = "Kilo (kg)")]
    public decimal? Weight { get; set; }

    [Display(Name = "Fotoğraf (isteğe bağlı)")]
    public IFormFile? Photo { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (BirthDate.HasValue && BirthDate.Value > IstanbulDate.Today)
        {
            yield return new ValidationResult(
                "Doğum tarihi gelecekte olamaz.",
                [nameof(BirthDate)]);
        }

    }
}

public sealed class AdminPetCreateViewModel : PetFormViewModel
{
    [Required(ErrorMessage = "Hayvan sahibi seçilmelidir.")]
    [Display(Name = "Hayvan sahibi")]
    public string OwnerId { get; set; } = string.Empty;

    public IReadOnlyList<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem> Members { get; set; } = [];
}
