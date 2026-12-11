using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Vet360.Web.Models.ViewModels;

public class VeterinarianSpecializationsViewModel
{
    [BindNever]
    public string VeterinarianName { get; set; } = string.Empty;

    public int[]? SpecializationIds { get; set; }

    [BindNever]
    public IReadOnlyList<SpecializationOptionViewModel> Options { get; set; } = [];
}

public class SpecializationOptionViewModel
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public bool IsSelected { get; set; }
}
